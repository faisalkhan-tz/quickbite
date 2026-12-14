using System.Net;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using QuickBite.Api.Data;

namespace QuickBite.IntegrationTests;

[Collection("api")]
public sealed class StartupTests(ApiFactory factory)
{
    [Fact]
    public async Task Unknown_route_returns_404_problem_details()
    {
        var client = factory.CreateClient();

        var response = await client.GetAsync("/api/nope");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Migrations_are_applied_at_startup()
    {
        _ = factory.CreateClient(); // forces the host (and its startup migration) to run

        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuickBiteDbContext>();

        Assert.Empty(await db.Database.GetPendingMigrationsAsync());
        Assert.Contains(await db.Database.GetAppliedMigrationsAsync(), m => m.EndsWith("_Initial"));
    }
}
