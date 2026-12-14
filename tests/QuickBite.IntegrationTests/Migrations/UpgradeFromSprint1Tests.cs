using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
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

    /// <summary>US-16 AC4: orders cancelled before reasons existed stay valid, with no reason or time.</summary>
    [Fact]
    public async Task Orders_cancelled_before_reasons_existed_remain_valid()
    {
        await MigrateAsync("AddDishIsVegetarian");
        int orderId;
        await using (var connection = await OpenAsync())
        {
            await using var insert = new NpgsqlCommand(
                """
                INSERT INTO "Orders" ("CustomerId", "RestaurantId", "Status", "Subtotal", "DeliveryFee", "Total",
                                      "PlacedAt", "StatusChangedAt")
                VALUES (1, 1, 'Cancelled', 249.00, 40.00, 289.00,
                        '2026-12-10T12:00:00Z', '2026-12-10T12:05:00Z')
                RETURNING "Id";
                """, connection);
            orderId = (int)(await insert.ExecuteScalarAsync())!;
            await using var line = new NpgsqlCommand(
                """
                INSERT INTO "OrderItem" ("OrderId", "DishId", "DishName", "UnitPrice", "Quantity", "LineTotal")
                VALUES (@order, 1, 'Paneer Tikka', 249.00, 1, 249.00);
                """, connection);
            line.Parameters.AddWithValue("order", orderId);
            await line.ExecuteNonQueryAsync();
        }

        // Start the real API on this database: it applies the remaining migrations at startup.
        await using var api = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
        {
            builder.UseEnvironment("Testing");
            builder.ConfigureAppConfiguration((_, config) => config.AddInMemoryCollection(
                new Dictionary<string, string?> { ["ConnectionStrings:QuickBite"] = _db.GetConnectionString() }));
        });
        var response = await api.CreateClient().GetAsync($"/api/orders/{orderId}");

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var order = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        Assert.Equal("Cancelled", order.GetProperty("status").GetString());
        Assert.Equal(289.00m, order.GetProperty("total").GetDecimal());
        Assert.Equal(new DateTimeOffset(2026, 12, 10, 12, 5, 0, TimeSpan.Zero),
            order.GetProperty("statusChangedAt").GetDateTimeOffset());
        Assert.Single(order.GetProperty("items").EnumerateArray());
        Assert.Equal(JsonValueKind.Null, order.GetProperty("cancellationReason").ValueKind);
        Assert.Equal(JsonValueKind.Null, order.GetProperty("cancelledAt").ValueKind);
    }
}
