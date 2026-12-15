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
    public async Task Every_operation_has_a_name_and_a_description()
    {
        using var development = factory.WithWebHostBuilder(builder => builder.UseEnvironment("Development"));
        var document = JsonDocument.Parse(await development.CreateClient().GetStringAsync("/openapi/v1.json")).RootElement;

        var operations = document.GetProperty("paths").EnumerateObject()
            .SelectMany(path => path.Value.EnumerateObject().Select(op => (Name: $"{op.Name.ToUpperInvariant()} {path.Name}", Op: op.Value)))
            .ToList();

        Assert.Equal(16, operations.Count); // 4 restaurant, 5 dish, 2 customer and 5 order endpoints
        foreach (var (name, op) in operations)
        {
            Assert.True(op.TryGetProperty("summary", out var summary) && summary.GetString() is { Length: > 0 }, $"{name} has no summary");
            Assert.True(op.TryGetProperty("description", out var description) && description.GetString() is { Length: > 0 }, $"{name} has no description");
        }

        Assert.Equal("Place an order", operations.Single(o => o.Name == "POST /api/orders").Op.GetProperty("summary").GetString());
    }

    [Theory]
    [InlineData("OrderStatus", new[] { "Placed", "Preparing", "OutForDelivery", "Delivered", "Cancelled" })]
    [InlineData("DishCategory", new[] { "Starter", "MainCourse", "Dessert", "Beverage" })]
    public async Task Enums_are_documented_as_the_names_the_API_accepts(string schema, string[] names)
    {
        using var development = factory.WithWebHostBuilder(builder => builder.UseEnvironment("Development"));
        var document = JsonDocument.Parse(await development.CreateClient().GetStringAsync("/openapi/v1.json")).RootElement;

        var values = document.GetProperty("components").GetProperty("schemas").GetProperty(schema).GetProperty("enum");

        Assert.Equal(names, values.EnumerateArray().Select(v => v.GetString()));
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
        var page = await response.Content.ReadAsStringAsync();
        Assert.Contains("\"url\":\"openapi/v1.json\"", page);
        Assert.Contains("<title>QuickBite API</title>", page);
        // No vendor sign-up pop-up or "Deploy" toolbar in our API reference, and no telemetry sent to Scalar.
        Assert.Contains("\"showDeveloperTools\":\"never\"", page);
        Assert.Contains("\"telemetry\":false", page);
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
