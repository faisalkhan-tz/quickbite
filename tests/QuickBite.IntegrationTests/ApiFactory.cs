using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using QuickBite.Api.Data;
using Testcontainers.PostgreSql;

namespace QuickBite.IntegrationTests;

/// <summary>
/// Hosts the API in memory against a throwaway PostgreSQL container.
/// One instance is shared by every test class in the "api" collection.
/// </summary>
public sealed class ApiFactory : WebApplicationFactory<Program>, IAsyncLifetime
{
    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:17")
        .Build();

    public string ConnectionString => _db.GetConnectionString();

    /// <summary>Counts the SQL commands the API sends (see <see cref="QueryCounter"/>).</summary>
    public QueryCounter Queries { get; } = new();

    public async Task InitializeAsync() => await _db.StartAsync();

    async Task IAsyncLifetime.DisposeAsync()
    {
        await base.DisposeAsync();
        await _db.DisposeAsync();
    }

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment("Testing");
        builder.ConfigureServices(services =>
        {
            services.AddTransient<IStartupFilter, ThrowingEndpointStartupFilter>();
            services.ConfigureDbContext<QuickBiteDbContext>(options => options.AddInterceptors(Queries));
        });
        builder.ConfigureAppConfiguration((_, config) =>
            config.AddInMemoryCollection(new Dictionary<string, string?>
            {
                ["ConnectionStrings:QuickBite"] = ConnectionString,
            }));
    }
}
