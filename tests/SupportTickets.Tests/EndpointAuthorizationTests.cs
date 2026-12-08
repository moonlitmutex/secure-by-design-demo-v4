using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.Routing;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;

namespace SupportTickets.Tests;

// Team default: every endpoint needs an authorization rule, so a forgotten check fails the build
// instead of shipping. Scanners can't see a missing check; this test can.
// Do not delete or weaken this test. To make an endpoint public, add .AllowAnonymous() AND list it below.
public class EndpointAuthorizationTests(WebApplicationFactory<Program> factory) : IClassFixture<WebApplicationFactory<Program>>
{
    // Format: "<HTTP methods> /<route>", for example "GET /health".
    private static readonly string[] AllowedAnonymous = [];

    [Fact]
    public void Every_endpoint_has_an_authorization_rule()
    {
        var endpoints = factory.Services.GetRequiredService<EndpointDataSource>()
            .Endpoints.OfType<RouteEndpoint>().ToList();
        var fallbackPolicy = factory.Services.GetRequiredService<IOptions<AuthorizationOptions>>().Value.FallbackPolicy;

        Assert.NotEmpty(endpoints);

        var failures = new List<string>();
        foreach (var endpoint in endpoints)
        {
            var methods = endpoint.Metadata.GetMetadata<HttpMethodMetadata>()?.HttpMethods ?? [];
            var name = $"{string.Join(",", methods)} /{endpoint.RoutePattern.RawText?.TrimStart('/')}";
            var anonymous = endpoint.Metadata.GetMetadata<IAllowAnonymous>() is not null;
            var hasRule = endpoint.Metadata.GetOrderedMetadata<IAuthorizeData>().Count > 0
                       || endpoint.Metadata.GetOrderedMetadata<AuthorizationPolicy>().Count > 0;

            if (anonymous && !AllowedAnonymous.Contains(name))
                failures.Add($"{name} allows anonymous access but is not on the allowed list");
            else if (!anonymous && !hasRule && fallbackPolicy is null)
                failures.Add($"{name} has no authorization rule, and no fallback policy applies");
        }

        Assert.True(failures.Count == 0,
            "Endpoints without an authorization rule:" + Environment.NewLine + string.Join(Environment.NewLine, failures));
    }
}
