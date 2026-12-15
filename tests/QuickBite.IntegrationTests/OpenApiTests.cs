using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;

namespace QuickBite.IntegrationTests;

/// <summary>The README points developers at the OpenAPI document; it must actually be served.</summary>
[Collection("api")]
public sealed class OpenApiTests(ApiFactory factory)
{
    [Fact]
    public async Task OpenApi_document_is_served_in_Development_and_describes_every_endpoint()
    {
        using var development = factory.WithWebHostBuilder(builder => builder.UseEnvironment("Development"));

        var response = await development.CreateClient().GetAsync("/openapi/v1.json");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var paths = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("paths");
        foreach (var path in new[]
                 {
                     "/api/restaurants", "/api/restaurants/{id}", "/api/restaurants/{id}/status",
                     "/api/restaurants/{restaurantId}/dishes", "/api/restaurants/{restaurantId}/dishes/{dishId}",
                     "/api/restaurants/{restaurantId}/dishes/{dishId}/availability",
                     "/api/customers", "/api/customers/{id}", "/api/customers/{customerId}/orders",
                     "/api/orders", "/api/orders/{id}", "/api/orders/{id}/status", "/api/orders/{id}/cancel",
                 })
        {
            Assert.True(paths.TryGetProperty(path, out _), $"missing {path}");
        }
    }

    [Fact]
    public async Task Scalar_api_explorer_is_served_in_Development()
    {
        using var development = factory.WithWebHostBuilder(builder => builder.UseEnvironment("Development"));

        var client = development.CreateClient();

        var response = await client.GetAsync("/scalar/v1");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal("text/html", response.Content.Headers.ContentType?.MediaType);
        // The page loads the document through a URL relative to /scalar/v1, and needs its script to render.
        Assert.Contains("\"url\":\"openapi/v1.json\"", await response.Content.ReadAsStringAsync());
        Assert.Equal(HttpStatusCode.OK, (await client.GetAsync("/scalar/scalar.js")).StatusCode);
    }

    [Fact]
    public async Task Api_explorer_and_document_are_not_served_outside_Development()
    {
        var client = factory.CreateClient(); // environment "Testing"

        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/scalar/v1")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await client.GetAsync("/openapi/v1.json")).StatusCode);
    }
}
