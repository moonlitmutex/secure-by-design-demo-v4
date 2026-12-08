using System.Security.Claims;
using System.Text.Json.Serialization;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.EntityFrameworkCore;

const int MaxTitleLength = 200;
const int MaxDescriptionLength = 2000;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<TicketDb>(o => o.UseSqlite("Data Source=tickets.db"));
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddSingleton<SupportNotifier>();
builder.Services.AddAuthentication(DemoHeaderAuthenticationHandler.SchemeName)
    .AddScheme<AuthenticationSchemeOptions, DemoHeaderAuthenticationHandler>(
        DemoHeaderAuthenticationHandler.SchemeName, _ => { });
builder.Services.AddAuthorizationBuilder()
    .SetFallbackPolicy(new AuthorizationPolicyBuilder().RequireAuthenticatedUser().Build());
builder.Services.AddProblemDetails(options =>
{
    // A missing ticket and an inaccessible ticket must produce identical responses.
    options.CustomizeProblemDetails = context => context.ProblemDetails.Extensions.Remove("traceId");
});

var app = builder.Build();

app.UseExceptionHandler(new ExceptionHandlerOptions
{
    StatusCodeSelector = exception => exception is BadHttpRequestException badRequest
        ? badRequest.StatusCode
        : StatusCodes.Status500InternalServerError,
    SuppressDiagnosticsCallback = _ => true,
    ExceptionHandler = context =>
    {
        app.Logger.LogError("Request failed with status {StatusCode} (trace {TraceId}).",
            context.Response.StatusCode, context.TraceIdentifier);
        return WriteStatusProblem(context);
    }
});
app.UseStatusCodePages(context => WriteStatusProblem(context.HttpContext));
app.UseAuthentication();
app.UseAuthorization();

using (var scope = app.Services.CreateScope())
{
    var db = scope.ServiceProvider.GetRequiredService<TicketDb>();
    db.Database.EnsureCreated();

    if (!db.Tickets.Any())
    {
        var now = DateTime.UtcNow;
        db.Tickets.AddRange(
            new Ticket { Title = "Cannot log in", Description = "Login page returns an error.", Status = TicketStatus.Open, OwnerId = "alice", CreatedAt = now.AddDays(-3) },
            new Ticket { Title = "Invoice is wrong", Description = "The March invoice shows the wrong total.", Status = TicketStatus.InProgress, OwnerId = "alice", CreatedAt = now.AddDays(-2) },
            new Ticket { Title = "Feature question", Description = "How do I export my data?", Status = TicketStatus.Closed, OwnerId = "alice", CreatedAt = now.AddDays(-1) },
            new Ticket { Title = "Password reset email missing", Description = "I never received the reset email.", Status = TicketStatus.Open, OwnerId = "bob", CreatedAt = now.AddDays(-2) },
            new Ticket { Title = "Slow dashboard", Description = "The dashboard takes a long time to load.", Status = TicketStatus.InProgress, OwnerId = "bob", CreatedAt = now.AddDays(-1) });
        db.SaveChanges();
    }
}

app.MapPost("/tickets", async Task<Results<Created<TicketResponse>, ProblemHttpResult>> (
    CreateTicketRequest? request, ClaimsPrincipal user, TicketDb db, SupportNotifier notifier,
    CancellationToken cancellationToken) =>
{
    if (request?.Title is not { Length: <= MaxTitleLength } title ||
        request.Description is not { Length: <= MaxDescriptionLength } description ||
        string.IsNullOrWhiteSpace(title) || string.IsNullOrWhiteSpace(description))
    {
        return TypedResults.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid request");
    }

    var ticket = new Ticket
    {
        Title = title,
        Description = description,
        Status = TicketStatus.Open,
        OwnerId = GetCallerId(user),
        CreatedAt = DateTime.UtcNow
    };
    db.Tickets.Add(ticket);
    await db.SaveChangesAsync(cancellationToken);
    notifier.TicketCreated(ticket.Id);

    return TypedResults.Created($"/tickets/{ticket.Id}", TicketResponse.FromTicket(ticket));
});

app.MapGet("/tickets/{id:int}", async Task<Results<Ok<TicketResponse>, NotFound>> (
    int id, ClaimsPrincipal user, TicketDb db, CancellationToken cancellationToken) =>
{
    var userId = GetCallerId(user);
    var ticket = await db.Tickets.AsNoTracking()
        .SingleOrDefaultAsync(t => t.Id == id && t.OwnerId == userId, cancellationToken);
    return ticket is null ? TypedResults.NotFound() : TypedResults.Ok(TicketResponse.FromTicket(ticket));
});

app.MapGet("/tickets", async (ClaimsPrincipal user, TicketDb db, CancellationToken cancellationToken) =>
{
    var userId = GetCallerId(user);
    return await db.Tickets.AsNoTracking().Where(t => t.OwnerId == userId)
        .OrderByDescending(t => t.CreatedAt)
        .Select(t => TicketResponse.FromTicket(t))
        .ToListAsync(cancellationToken);
});

app.Run();

static Task WriteStatusProblem(HttpContext context) =>
    TypedResults.Problem(statusCode: context.Response.StatusCode).ExecuteAsync(context);

static string GetCallerId(ClaimsPrincipal user) =>
    user.FindFirstValue(ClaimTypes.NameIdentifier)
    ?? throw new InvalidOperationException("The authenticated caller has no identifier.");

public enum TicketStatus { Open, InProgress, Closed }

public class Ticket
{
    public int Id { get; set; }
    public string Title { get; set; } = "";
    public string Description { get; set; } = "";
    public TicketStatus Status { get; set; }
    public string OwnerId { get; set; } = "";
    public DateTime CreatedAt { get; set; }
}

public class TicketDb(DbContextOptions<TicketDb> options) : DbContext(options)
{
    public DbSet<Ticket> Tickets => Set<Ticket>();
}

// Tells the support team about new tickets.
public class SupportNotifier(IConfiguration config, ILogger<SupportNotifier> logger)
{
    private readonly bool apiKeyConfigured = !string.IsNullOrEmpty(config["Notifications:ApiKey"]);

    // Demo stub: a real implementation would call the notification service with the API key.
    public void TicketCreated(int ticketId) =>
        logger.LogInformation("Notification queued for ticket {TicketId} (API key configured: {Configured})", ticketId, apiKeyConfigured);
}

public partial class Program { }
