using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using QuickBite.Api.Data;
using QuickBite.Api.Orders;

namespace QuickBite.IntegrationTests.Orders;

[Collection("api")]
public sealed class AdvanceOrderTests(ApiFactory factory) : IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateClient();
    private int _restaurantId;
    private OrderDetailsResponse _order = null!;

    public async Task InitializeAsync()
    {
        _restaurantId = (await TestData.CreateRestaurantAsync(_client, open: true)).Id;
        var dish = await TestData.CreateDishAsync(_client, _restaurantId, 250m);
        var customer = await TestData.CreateCustomerAsync(_client);
        _order = await TestData.PlaceOrderAsync(_client, customer.Id, _restaurantId, (dish.Id, 2));
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private Task<HttpResponseMessage> AdvanceAsync(object status, int? orderId = null) =>
        _client.PatchAsJsonAsync($"/api/orders/{orderId ?? _order.Id}/status", new { status });

    private async Task<OrderDetailsResponse> AdvanceOkAsync(string status)
    {
        var response = await AdvanceAsync(status);
        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        return (await response.Content.ReadFromJsonAsync<OrderDetailsResponse>(TestData.Json))!;
    }

    private static async Task<string> DetailAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("detail").GetString()!;

    [Fact]
    public async Task Moves_through_full_lifecycle()
    {
        var preparing = await AdvanceOkAsync("Preparing");
        var outForDelivery = await AdvanceOkAsync("OutForDelivery");
        var delivered = await AdvanceOkAsync("Delivered");

        Assert.Equal(OrderStatus.Preparing, preparing.Status);
        Assert.Equal(OrderStatus.OutForDelivery, outForDelivery.Status);
        Assert.Equal(OrderStatus.Delivered, delivered.Status);
        Assert.True(preparing.StatusChangedAt > _order.StatusChangedAt);
        Assert.True(outForDelivery.StatusChangedAt > preparing.StatusChangedAt);
        Assert.True(delivered.StatusChangedAt > outForDelivery.StatusChangedAt);

        var stored = await _client.GetFromJsonAsync<OrderDetailsResponse>($"/api/orders/{_order.Id}", TestData.Json);
        Assert.Equal(OrderStatus.Delivered, stored!.Status);
        Assert.Equal(delivered.StatusChangedAt, stored.StatusChangedAt);
        Assert.Equal(_order.PlacedAt, stored.PlacedAt);
        Assert.Equal(_order.Total, stored.Total);
    }

    [Theory]
    [InlineData("OutForDelivery")]
    [InlineData("Delivered")]
    [InlineData("Placed")]
    public async Task Skipping_a_step_or_staying_put_from_Placed_returns_409(string status)
    {
        var response = await AdvanceAsync(status);

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("Placed", await DetailAsync(response));
    }

    [Fact]
    public async Task Going_backwards_returns_409()
    {
        await AdvanceOkAsync("Preparing");

        var response = await AdvanceAsync("Placed");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Moving_to_Cancelled_is_not_a_step_forward()
    {
        var response = await AdvanceAsync("Cancelled");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
    }

    [Fact]
    public async Task Delivered_order_cannot_change()
    {
        await AdvanceOkAsync("Preparing");
        await AdvanceOkAsync("OutForDelivery");
        await AdvanceOkAsync("Delivered");

        var response = await AdvanceAsync("Preparing");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("can no longer change", await DetailAsync(response));
    }

    [Fact]
    public async Task Rejected_change_leaves_the_order_untouched()
    {
        await AdvanceAsync("Delivered");

        var stored = await _client.GetFromJsonAsync<OrderDetailsResponse>($"/api/orders/{_order.Id}", TestData.Json);
        Assert.Equal(OrderStatus.Placed, stored!.Status);
        Assert.Equal(_order.StatusChangedAt, stored.StatusChangedAt);
    }

    [Fact]
    public async Task Unknown_order_404()
    {
        var response = await AdvanceAsync("Preparing", orderId: 999_999);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Theory]
    [InlineData("Eaten")]
    [InlineData(1)]
    [InlineData(null)]
    public async Task Unknown_or_missing_status_400(object? status)
    {
        var response = await AdvanceAsync(status!);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Closing_restaurant_does_not_affect_existing_orders()
    {
        await TestData.SetRestaurantOpenAsync(_client, _restaurantId, false);

        var preparing = await AdvanceOkAsync("Preparing");

        Assert.Equal(OrderStatus.Preparing, preparing.Status);
    }

    [Fact]
    public async Task Saving_a_stale_copy_of_an_order_is_refused_by_its_row_version()
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuickBiteDbContext>();
        var stale = await db.Orders.SingleAsync(o => o.Id == _order.Id);   // read while still Placed

        await AdvanceOkAsync("Preparing");                                   // someone else changes it

        stale.Status = OrderStatus.Cancelled;
        await Assert.ThrowsAsync<DbUpdateConcurrencyException>(() => db.SaveChangesAsync());
    }

    [Fact]
    public async Task Concurrent_advances_one_wins()
    {
        var responses = await Task.WhenAll(AdvanceAsync("Preparing"), AdvanceAsync("Preparing"));

        Assert.Equal(
            [HttpStatusCode.OK, HttpStatusCode.Conflict],
            responses.Select(r => r.StatusCode).Order());
    }
}
