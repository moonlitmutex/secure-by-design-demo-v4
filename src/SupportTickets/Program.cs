using System.Text.Json.Serialization;
using Microsoft.EntityFrameworkCore;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddDbContext<TicketDb>(o => o.UseSqlite("Data Source=tickets.db"));
builder.Services.ConfigureHttpJsonOptions(o => o.SerializerOptions.Converters.Add(new JsonStringEnumConverter()));
builder.Services.AddSingleton<SupportNotifier>();

var app = builder.Build();

// Show full error details to make troubleshooting easier.
app.UseDeveloperExceptionPage();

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

app.MapPost("/tickets", async (Ticket ticket, HttpRequest request, TicketDb db, SupportNotifier notifier) =>
{
    // Fill in defaults for anything the client did not send.
    if (string.IsNullOrEmpty(ticket.OwnerId))
        ticket.OwnerId = request.Headers["X-User-Id"].ToString();
    if (ticket.CreatedAt == default)
        ticket.CreatedAt = DateTime.UtcNow;

    db.Tickets.Add(ticket);
    await db.SaveChangesAsync();
    notifier.TicketCreated(ticket);

    return Results.Created($"/tickets/{ticket.Id}", ticket);
});

app.MapGet("/tickets/{id:int}", async (int id, TicketDb db) =>
    await db.Tickets.FindAsync(id) is { } ticket ? Results.Ok(ticket) : Results.NotFound());

app.MapGet("/tickets", async (HttpRequest request, TicketDb db) =>
{
    var userId = request.Headers["X-User-Id"].ToString();
    var query = db.Tickets.AsQueryable();
    if (!string.IsNullOrEmpty(userId))
        query = query.Where(t => t.OwnerId == userId);

    return await query.OrderByDescending(t => t.CreatedAt).ToListAsync();
});

app.Run();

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
    private readonly string apiKey = config["Notifications:ApiKey"] ?? "";

    // Demo stub: a real implementation would call the notification service with the API key.
    public void TicketCreated(Ticket ticket) =>
        logger.LogInformation("Notification queued for ticket {TicketId} (API key configured: {Configured})", ticket.Id, apiKey.Length > 0);
}

public partial class Program { }
