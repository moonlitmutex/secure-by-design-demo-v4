using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc.Testing;

namespace SupportTickets.Tests;

public class TicketApiTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    private HttpClient ClientFor(string user)
    {
        var client = factory.CreateClient();
        client.DefaultRequestHeaders.Add("X-User-Id", user);
        return client;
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
    public async Task Owner_can_view_a_ticket_by_id()
    {
        var response = await ClientFor("alice").GetAsync("/tickets/1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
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
