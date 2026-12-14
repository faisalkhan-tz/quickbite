using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql;
using QuickBite.Api.Data;
using Testcontainers.PostgreSql;

namespace QuickBite.IntegrationTests.Migrations;

/// <summary>
/// Sprint 2 rule: the live Sprint 1 database is upgraded, never recreated. Each test gets its own database
/// at the Sprint 1 schema (migration <see cref="Sprint1Migration"/>), adds data the way Sprint 1 would have,
/// then applies every later migration and checks nothing was lost.
/// </summary>
public sealed class UpgradeFromSprint1Tests : IAsyncLifetime
{
    private const string Sprint1Migration = "SeedSampleData";

    private readonly PostgreSqlContainer _db = new PostgreSqlBuilder("postgres:17").Build();

    public Task InitializeAsync() => _db.StartAsync();

    public Task DisposeAsync() => _db.DisposeAsync().AsTask();

    private QuickBiteDbContext NewContext() =>
        new(new DbContextOptionsBuilder<QuickBiteDbContext>().UseNpgsql(_db.GetConnectionString()).Options);

    private async Task MigrateAsync(string? target)
    {
        await using var db = NewContext();
        await db.GetService<IMigrator>().MigrateAsync(target);
    }

    private async Task<NpgsqlConnection> OpenAsync()
    {
        var connection = new NpgsqlConnection(_db.GetConnectionString());
        await connection.OpenAsync();
        return connection;
    }

    [Fact]
    public async Task Existing_dishes_become_non_vegetarian()
    {
        await MigrateAsync(Sprint1Migration);
        int dishId;
        await using (var connection = await OpenAsync())
        {
            await using var insert = new NpgsqlCommand(
                """
                INSERT INTO "Dishes" ("RestaurantId", "Name", "Description", "Price", "Category", "IsAvailable")
                VALUES (1, 'Sprint 1 Thali', 'Made before vegetarian flags existed', 199.50, 'MainCourse', FALSE)
                RETURNING "Id"
                """, connection);
            dishId = (int)(await insert.ExecuteScalarAsync())!;
        }

        await MigrateAsync(null);

        await using (var connection = await OpenAsync())
        {
            await using var read = new NpgsqlCommand(
                """
                SELECT "RestaurantId", "Name", "Description", "Price", "Category", "IsAvailable", "IsVegetarian"
                FROM "Dishes" WHERE "Id" = @id
                """, connection);
            read.Parameters.AddWithValue("id", dishId);
            await using var row = await read.ExecuteReaderAsync();
            Assert.True(await row.ReadAsync());
            Assert.Equal(1, row.GetInt32(0));
            Assert.Equal("Sprint 1 Thali", row.GetString(1));
            Assert.Equal("Made before vegetarian flags existed", row.GetString(2));
            Assert.Equal(199.50m, row.GetDecimal(3));
            Assert.Equal("MainCourse", row.GetString(4));
            Assert.False(row.GetBoolean(5));
            Assert.False(row.GetBoolean(6));
        }

        await using (var connection = await OpenAsync())
        {
            await using var counts = new NpgsqlCommand(
                """SELECT COUNT(*), COUNT(*) FILTER (WHERE "IsVegetarian") FROM "Dishes" """, connection);
            await using var row = await counts.ExecuteReaderAsync();
            await row.ReadAsync();
            Assert.Equal(17, row.GetInt64(0)); // 16 sample dishes + the one added above, none lost
            Assert.Equal(0, row.GetInt64(1));
        }
    }
}
