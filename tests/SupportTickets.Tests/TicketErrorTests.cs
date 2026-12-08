using System.Collections.Concurrent;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace SupportTickets.Tests;

public class TicketErrorTests(TicketApiFactory factory) : IClassFixture<TicketApiFactory>
{
    private const string FailureMessage = "Internal failure at C:\\private\\ticket-store.cs";

    [Theory]
    [InlineData("Development")]
    [InlineData("Production")]
    public async Task Unexpected_failures_are_generic_in_every_environment(string environment)
    {
        using var logs = new TestLogProvider();
        using var testApp = factory.WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment(environment);
            builder.ConfigureServices(services => services.AddSingleton<IStartupFilter>(new FailureEndpoint()));
            builder.ConfigureLogging(logging => logging.AddProvider(logs));
        });
        using var client = testApp.CreateClient();
        client.DefaultRequestHeaders.Add("X-User-Id", "alice");
        client.DefaultRequestHeaders.Accept.ParseAdd("text/html");
        using var response = await client.GetAsync("/test/failure");

        var problem = await ReadProblemAsync(response, HttpStatusCode.InternalServerError);
        Assert.DoesNotContain("Internal failure", problem);
        Assert.DoesNotContain("ticket-store.cs", problem);
        Assert.DoesNotContain(nameof(InvalidOperationException), problem);
        Assert.DoesNotContain(logs.Messages, message => message.Contains(FailureMessage));
        Assert.Contains(logs.Messages, message => message.Contains("500", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Client_errors_return_generic_problems_without_echoing_input()
    {
        using var client = factory.CreateClient();
        using var unauthenticated = await client.GetAsync("/tickets");
        await ReadProblemAsync(unauthenticated, HttpStatusCode.Unauthorized);

        client.DefaultRequestHeaders.Add("X-User-Id", "alice");
        using var missing = await client.GetAsync("/tickets/0");
        await ReadProblemAsync(missing, HttpStatusCode.NotFound);

        using var malformed = new StringContent("""{"title":"Private input""", Encoding.UTF8, "application/json");
        using var invalid = await client.PostAsync("/tickets", malformed);
        var problem = await ReadProblemAsync(invalid, HttpStatusCode.BadRequest);
        Assert.DoesNotContain("Private input", problem);
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public async Task Notifier_does_not_log_ticket_content_or_its_configuration_value(bool configured)
    {
        using var logs = new TestLogProvider();
        var configurationValue = Guid.NewGuid().ToString();
        using var testApp = factory.WithWebHostBuilder(builder =>
        {
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                new Dictionary<string, string?> { ["Notifications:ApiKey"] = configured ? configurationValue : null }));
            builder.ConfigureLogging(logging => logging.AddProvider(logs));
        });
        using var client = testApp.CreateClient();
        client.DefaultRequestHeaders.Add("X-User-Id", "alice");
        const string title = "Private ticket title";
        const string description = "Private details from the ticket";
        using var created = await client.PostAsJsonAsync("/tickets", new { title, description });

        Assert.Equal(HttpStatusCode.Created, created.StatusCode);
        var ticket = await created.Content.ReadFromJsonAsync<JsonElement>();
        var id = ticket.GetProperty("id").GetInt32();
        Assert.Contains(logs.Messages, message => message.Contains($"ticket {id} (API key configured: {configured})"));
        Assert.DoesNotContain(logs.Messages, message => message.Contains(title) ||
            message.Contains(description) || message.Contains(configurationValue));
    }

    [Fact]
    public void Appsettings_do_not_supply_a_notification_key()
    {
        var root = factory.Services.GetRequiredService<IWebHostEnvironment>().ContentRootPath;
        var files = Directory.GetFiles(root, "appsettings*.json");
        Assert.NotEmpty(files);

        foreach (var file in files)
        {
            var settings = new ConfigurationBuilder().AddJsonFile(file).Build();
            Assert.False(settings["Notifications:ApiKey"] is not null,
                $"{Path.GetFileName(file)} must not define a notification API key.");
        }
    }

    private static async Task<string> ReadProblemAsync(HttpResponseMessage response, HttpStatusCode status)
    {
        Assert.Equal(status, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
        var body = await response.Content.ReadAsStringAsync();
        using var json = JsonDocument.Parse(body);
        Assert.Equal((int)status, json.RootElement.GetProperty("status").GetInt32());
        Assert.False(string.IsNullOrWhiteSpace(json.RootElement.GetProperty("title").GetString()));
        Assert.False(json.RootElement.TryGetProperty("detail", out _));
        Assert.False(json.RootElement.TryGetProperty("instance", out _));
        return body;
    }

    private sealed class FailureEndpoint : IStartupFilter
    {
        public Action<IApplicationBuilder> Configure(Action<IApplicationBuilder> next) => app =>
        {
            next(app);
            app.UseEndpoints(endpoints => endpoints.MapGet("/test/failure",
                static IResult () => throw new InvalidOperationException(FailureMessage)));
        };
    }
}

internal sealed class TestLogProvider : ILoggerProvider
{
    public ConcurrentQueue<string> Messages { get; } = new();

    public ILogger CreateLogger(string categoryName) => new TestLogger(Messages);

    public void Dispose() { }

    private sealed class TestLogger(ConcurrentQueue<string> messages) : ILogger
    {
        public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
        public bool IsEnabled(LogLevel logLevel) => true;

        public void Log<TState>(LogLevel logLevel, EventId eventId, TState state, Exception? exception,
            Func<TState, Exception?, string> formatter) =>
            messages.Enqueue($"{formatter(state, exception)} {exception}");
    }
}
