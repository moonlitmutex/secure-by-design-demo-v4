using System.Text.Json;

/// <summary>Client-supplied fields for a new ticket.</summary>
internal sealed record CreateTicketRequest(string? Title, string? Description)
{
    public static async ValueTask<CreateTicketRequest?> BindAsync(HttpContext context)
    {
        var request = context.Request;
        // Create uses the same generic 400 for malformed JSON and unsupported content types.
        if (!request.HasJsonContentType() ||
            request.GetTypedHeaders().ContentType is { Charset.HasValue: true, Encoding: null })
        {
            return null;
        }

        try
        {
            return await request.ReadFromJsonAsync<CreateTicketRequest>(context.RequestAborted);
        }
        catch (JsonException)
        {
            return null;
        }
    }
}

/// <summary>The ticket fields visible to its owner.</summary>
internal sealed record TicketResponse(
    int Id, string Title, string Description, TicketStatus Status, string OwnerId, DateTimeOffset CreatedAt)
{
    internal static TicketResponse FromTicket(Ticket ticket) =>
        new(ticket.Id, ticket.Title, ticket.Description, ticket.Status, ticket.OwnerId,
            new DateTimeOffset(ticket.CreatedAt, TimeSpan.Zero));
}
