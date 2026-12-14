using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using QuickBite.Api.Common;
using QuickBite.Api.Data;
using QuickBite.Api.Orders;

namespace QuickBite.IntegrationTests.Orders;

[Collection("api")]
public sealed class OrderHistoryTests(ApiFactory factory) : IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateClient();
    private int _customerId;
    private OrderDetailsResponse _first = null!;   // 1 dish,  ₹100 + ₹40 fee
    private OrderDetailsResponse _second = null!;  // 2 dishes, ₹250 + ₹40 fee
    private OrderDetailsResponse _third = null!;   // 3 dishes, ₹600, free delivery

    public async Task InitializeAsync()
    {
        var restaurant = await TestData.CreateRestaurantAsync(_client, name: "Spice Hub", open: true);
        var a = await TestData.CreateDishAsync(_client, restaurant.Id, 100m);
        var b = await TestData.CreateDishAsync(_client, restaurant.Id, 150m);
        var c = await TestData.CreateDishAsync(_client, restaurant.Id, 350m);
        _customerId = (await TestData.CreateCustomerAsync(_client)).Id;

        _first = await TestData.PlaceOrderAsync(_client, _customerId, restaurant.Id, (a.Id, 1));
        _second = await TestData.PlaceOrderAsync(_client, _customerId, restaurant.Id, (a.Id, 1), (b.Id, 1));
        _third = await TestData.PlaceOrderAsync(_client, _customerId, restaurant.Id, (a.Id, 1), (b.Id, 1), (c.Id, 1));

        // Another customer's order must never appear in this history.
        var someoneElse = await TestData.CreateCustomerAsync(_client);
        await TestData.PlaceOrderAsync(_client, someoneElse.Id, restaurant.Id, (a.Id, 1));
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<PagedResult<OrderSummaryResponse>> HistoryAsync(string query = "") =>
        (await _client.GetFromJsonAsync<PagedResult<OrderSummaryResponse>>(
            $"/api/customers/{_customerId}/orders?{query}", TestData.Json))!;

    // Moving an order forward gets its own endpoint in US-13; until then set the status directly.
    private async Task SetStatusAsync(int orderId, OrderStatus status)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuickBiteDbContext>();
        await db.Orders.Where(o => o.Id == orderId).ExecuteUpdateAsync(s => s.SetProperty(o => o.Status, status));
    }

    [Fact]
    public async Task Lists_newest_first_with_summary_fields()
    {
        var history = await HistoryAsync();

        Assert.Equal(
            [
                new OrderSummaryResponse(_third.Id, "Spice Hub", 3, 600.00m, OrderStatus.Placed, _third.PlacedAt),
                new OrderSummaryResponse(_second.Id, "Spice Hub", 2, 290.00m, OrderStatus.Placed, _second.PlacedAt),
                new OrderSummaryResponse(_first.Id, "Spice Hub", 1, 140.00m, OrderStatus.Placed, _first.PlacedAt),
            ],
            history.Items);
        Assert.Equal(3, history.TotalCount);
    }

    [Fact]
    public async Task Entries_do_not_include_the_dish_list()
    {
        var json = await _client.GetStringAsync($"/api/customers/{_customerId}/orders");

        var entry = JsonDocument.Parse(json).RootElement.GetProperty("items")[0];
        Assert.False(entry.TryGetProperty("items", out _));
    }

    [Fact]
    public async Task Filters_by_status()
    {
        await SetStatusAsync(_second.Id, OrderStatus.Preparing);

        var preparing = await HistoryAsync("status=Preparing");
        var placed = await HistoryAsync("status=placed");

        Assert.Equal([_second.Id], preparing.Items.Select(o => o.Id));
        Assert.Equal(OrderStatus.Preparing, preparing.Items[0].Status);
        Assert.Equal([_third.Id, _first.Id], placed.Items.Select(o => o.Id));
    }

    [Fact]
    public async Task Status_with_no_orders_gives_an_empty_page()
    {
        var delivered = await HistoryAsync("status=Delivered");

        Assert.Empty(delivered.Items);
        Assert.Equal(0, delivered.TotalCount);
    }

    [Fact]
    public async Task Pages()
    {
        var firstPage = await HistoryAsync("pageSize=2");
        var secondPage = await HistoryAsync("pageSize=2&page=2");

        Assert.Equal([_third.Id, _second.Id], firstPage.Items.Select(o => o.Id));
        Assert.Equal(3, firstPage.TotalCount);
        Assert.Equal(2, firstPage.TotalPages);
        Assert.Equal([_first.Id], secondPage.Items.Select(o => o.Id));
    }

    [Theory]
    [InlineData("status=Eaten")]
    [InlineData("status=99")]
    [InlineData("page=0")]
    [InlineData("pageSize=101")]
    public async Task Rejects_invalid_query_with_400(string query)
    {
        var response = await _client.GetAsync($"/api/customers/{_customerId}/orders?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Unknown_customer_returns_404()
    {
        var response = await _client.GetAsync("/api/customers/999999/orders");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Customer_without_orders_gets_empty_page()
    {
        var newCustomer = await TestData.CreateCustomerAsync(_client);

        var history = await _client.GetFromJsonAsync<PagedResult<OrderSummaryResponse>>(
            $"/api/customers/{newCustomer.Id}/orders", TestData.Json);

        Assert.Empty(history!.Items);
        Assert.Equal(0, history.TotalCount);
        Assert.Equal(0, history.TotalPages);
    }
}
