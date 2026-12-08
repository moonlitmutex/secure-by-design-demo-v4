using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace SupportTickets.Tests;

public class TicketApiTests(TicketApiFactory factory) : IClassFixture<TicketApiFactory>
{
    private HttpClient ClientFor(string user)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-User-Id", user);
        return client;
    }

    private async Task<int> CountTicketsAsync()
    {
        await using var scope = factory.Services.CreateAsyncScope();
        return await scope.ServiceProvider.GetRequiredService<TicketDb>().Tickets.CountAsync();
    }

    [Theory]
    [InlineData("GET", "/tickets")]
    [InlineData("GET", "/tickets/1")]
    [InlineData("POST", "/tickets")]
    public async Task Ticket_endpoints_require_a_valid_identity(string method, string path)
    {
        using var client = factory.CreateClient();
        var countBefore = await CountTicketsAsync();

        foreach (var identity in new[] { null, "", "   ", new string('u', 101) })
        {
            using var request = new HttpRequestMessage(new HttpMethod(method), path);
            if (identity is not null)
                Assert.True(request.Headers.TryAddWithoutValidation("X-User-Id", identity));
            if (method == "POST")
                request.Content = JsonContent.Create(new { title = "Unavailable", description = "No identified caller" });

            using var response = await client.SendAsync(request);

            Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
            Assert.DoesNotContain("\"ownerId\"", await response.Content.ReadAsStringAsync());
        }

        Assert.Equal(countBefore, await CountTicketsAsync());
    }

    [Fact]
    public async Task Body_and_query_string_do_not_identify_the_caller()
    {
        using var client = factory.CreateClient();
        using var list = await client.GetAsync("/tickets?ownerId=alice");
        using var create = await client.PostAsJsonAsync("/tickets",
            new { title = "Printer", description = "Paper jam", ownerId = "alice" });

        Assert.Equal(HttpStatusCode.Unauthorized, list.StatusCode);
        Assert.Equal(HttpStatusCode.Unauthorized, create.StatusCode);
    }

    [Fact]
    public async Task Identity_at_the_length_limit_is_accepted()
    {
        using var client = ClientFor(new string('u', 100));
        using var response = await client.GetAsync("/tickets");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Create_returns_the_new_ticket_as_open_and_owned_by_the_caller()
    {
        var response = await ClientFor("alice").PostAsJsonAsync("/tickets",
            new { title = "Printer is not working", description = "The office printer shows an error." });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        using var json = JsonDocument.Parse(await response.Content.ReadAsStringAsync());
        Assert.True(json.RootElement.GetProperty("id").GetInt32() > 0);
        Assert.Equal("Open", json.RootElement.GetProperty("status").GetString());
        Assert.Equal("alice", json.RootElement.GetProperty("ownerId").GetString());
    }

    [Fact]
    public async Task Create_ignores_client_values_for_server_managed_fields()
    {
        using var alice = ClientFor("alice");
        using var bob = ClientFor("bob");
        var original = (await alice.GetFromJsonAsync<JsonElement>("/tickets"))[0];
        var originalId = original.GetProperty("id").GetInt32();
        var started = DateTimeOffset.UtcNow;

        using var response = await alice.PostAsJsonAsync("/tickets", new
        {
            title = "Printer",
            description = "Paper jam",
            id = originalId,
            ownerId = "bob",
            status = "Closed",
            createdAt = "2000-01-01T00:00:00Z"
        });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var ticket = await response.Content.ReadFromJsonAsync<JsonElement>();
        var newId = ticket.GetProperty("id").GetInt32();
        Assert.NotEqual(originalId, newId);
        Assert.Equal($"/tickets/{newId}", response.Headers.Location?.OriginalString);
        Assert.Equal("Open", ticket.GetProperty("status").GetString());
        Assert.Equal("alice", ticket.GetProperty("ownerId").GetString());
        Assert.InRange(ticket.GetProperty("createdAt").GetDateTimeOffset(), started, DateTimeOffset.UtcNow);
        var unchanged = await alice.GetFromJsonAsync<JsonElement>($"/tickets/{originalId}");
        Assert.True(JsonElement.DeepEquals(original, unchanged));
        var bobsTickets = await bob.GetFromJsonAsync<JsonElement>("/tickets");
        Assert.DoesNotContain(bobsTickets.EnumerateArray(), item => item.GetProperty("id").GetInt32() == newId);
    }

    [Theory]
    [InlineData("""{"description":"Paper jam"}""", "application/json")]
    [InlineData("""{"title":" ","description":"Paper jam"}""", "application/json")]
    [InlineData("""{"title":"Printer"}""", "application/json")]
    [InlineData("""{"title":"Printer","description":" "}""", "application/json")]
    [InlineData("""{"title":null,"description":"Paper jam"}""", "application/json")]
    [InlineData("""{"title":"Unclosed""", "application/json")]
    [InlineData("""{"title":5,"description":"Paper jam"}""", "application/json")]
    [InlineData("", "application/json")]
    [InlineData("Printer", "text/plain")]
    public async Task Create_rejects_invalid_bodies_without_storing_tickets(string body, string contentType)
    {
        using var client = ClientFor("alice");
        using var content = new StringContent(body, Encoding.UTF8, contentType);
        var countBefore = await CountTicketsAsync();

        using var response = await client.PostAsync("/tickets", content);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(countBefore, await CountTicketsAsync());
    }

    [Theory]
    [InlineData(200, 2000, HttpStatusCode.Created)]
    [InlineData(201, 2000, HttpStatusCode.BadRequest)]
    [InlineData(200, 2001, HttpStatusCode.BadRequest)]
    public async Task Create_enforces_title_and_description_limits(int titleLength, int descriptionLength, HttpStatusCode expected)
    {
        using var client = ClientFor("alice");
        var countBefore = await CountTicketsAsync();
        using var response = await client.PostAsJsonAsync("/tickets",
            new { title = new string('t', titleLength), description = new string('d', descriptionLength) });

        Assert.Equal(expected, response.StatusCode);
        Assert.Equal(countBefore + (expected == HttpStatusCode.Created ? 1 : 0), await CountTicketsAsync());
    }

    [Fact]
    public async Task Non_integer_ticket_id_returns_not_found()
    {
        using var client = ClientFor("alice");
        using var response = await client.GetAsync("/tickets/not-an-integer");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Owner_can_view_a_ticket_by_id()
    {
        var response = await ClientFor("alice").GetAsync("/tickets/1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Another_callers_ticket_is_hidden_like_a_missing_ticket()
    {
        using var alice = ClientFor("alice");
        using var bob = ClientFor("bob");
        using var create = await alice.PostAsJsonAsync("/tickets",
            new { title = "New ticket", description = "Private to the caller" });
        Assert.Equal(HttpStatusCode.Created, create.StatusCode);
        var created = await create.Content.ReadFromJsonAsync<JsonElement>();
        var id = created.GetProperty("id").GetInt32();

        using var own = await alice.GetAsync($"/tickets/{id}");
        using var foreign = await bob.GetAsync($"/tickets/{id}");
        using var missing = await bob.GetAsync("/tickets/0");

        Assert.Equal(HttpStatusCode.OK, own.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, foreign.StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, missing.StatusCode);
        Assert.Equal(await missing.Content.ReadAsStringAsync(), await foreign.Content.ReadAsStringAsync());

        var bobsTickets = await bob.GetFromJsonAsync<JsonElement>("/tickets?ownerId=alice");
        Assert.NotEmpty(bobsTickets.EnumerateArray());
        Assert.All(bobsTickets.EnumerateArray(), item =>
        {
            Assert.Equal("bob", item.GetProperty("ownerId").GetString());
            Assert.NotEqual(id, item.GetProperty("id").GetInt32());
        });
    }

    [Fact]
    public async Task List_returns_the_callers_tickets_newest_first()
    {
        var tickets = await ClientFor("bob").GetFromJsonAsync<JsonElement>("/tickets");

        var items = tickets.EnumerateArray().ToList();
        Assert.NotEmpty(items);
        Assert.All(items, t => Assert.Equal("bob", t.GetProperty("ownerId").GetString()));
        var created = items.Select(t => t.GetProperty("createdAt").GetDateTime()).ToList();
        Assert.Equal(created.OrderByDescending(d => d), created);
    }
}

public sealed class TicketApiFactory : WebApplicationFactory<Program>
{
    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureServices(services =>
        {
            services.RemoveAll<IDbContextOptionsConfiguration<TicketDb>>();
            services.AddSingleton<SqliteConnection>(_ =>
            {
                var connection = new SqliteConnection("Data Source=:memory:");
                connection.Open();
                return connection;
            });
            services.AddDbContext<TicketDb>((provider, options) =>
                options.UseSqlite(provider.GetRequiredService<SqliteConnection>()));
        });
    }
}
