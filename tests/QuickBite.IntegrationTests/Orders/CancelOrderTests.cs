using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using QuickBite.Api.Orders;

namespace QuickBite.IntegrationTests.Orders;

[Collection("api")]
public sealed class CancelOrderTests(ApiFactory factory) : IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateClient();
    private OrderDetailsResponse _order = null!;

    public async Task InitializeAsync()
    {
        var restaurantId = (await TestData.CreateRestaurantAsync(_client, open: true)).Id;
        var dish = await TestData.CreateDishAsync(_client, restaurantId, 180m);
        var customer = await TestData.CreateCustomerAsync(_client);
        _order = await TestData.PlaceOrderAsync(_client, customer.Id, restaurantId, (dish.Id, 1));
    }

    public Task DisposeAsync() => Task.CompletedTask;

    // Sprint 2 (US-16): cancelling requires a reason.
    private Task<HttpResponseMessage> CancelAsync(int? orderId = null) =>
        _client.PostAsJsonAsync($"/api/orders/{orderId ?? _order.Id}/cancel", new { reason = "Ordered by mistake" });

    private Task<HttpResponseMessage> AdvanceAsync(string status) =>
        _client.PatchAsJsonAsync($"/api/orders/{_order.Id}/status", new { status });

    private static async Task<string> DetailAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement.GetProperty("detail").GetString()!;

    [Fact]
    public async Task Cancels_placed_order()
    {
        var response = await CancelAsync();

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var cancelled = (await response.Content.ReadFromJsonAsync<OrderDetailsResponse>(TestData.Json))!;
        Assert.Equal(_order.Id, cancelled.Id);
        Assert.Equal(OrderStatus.Cancelled, cancelled.Status);
        Assert.True(cancelled.StatusChangedAt > _order.StatusChangedAt);
        Assert.Equal(_order.Total, cancelled.Total);

        var stored = await _client.GetFromJsonAsync<OrderDetailsResponse>($"/api/orders/{_order.Id}", TestData.Json);
        Assert.Equal(OrderStatus.Cancelled, stored!.Status);
        Assert.Equal(cancelled.StatusChangedAt, stored.StatusChangedAt);
    }

    [Fact]
    public async Task Cancel_after_preparing_returns_409_with_reason()
    {
        Assert.Equal(HttpStatusCode.OK, (await AdvanceAsync("Preparing")).StatusCode);

        var response = await CancelAsync();

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("Preparing", await DetailAsync(response));
        var stored = await _client.GetFromJsonAsync<OrderDetailsResponse>($"/api/orders/{_order.Id}", TestData.Json);
        Assert.Equal(OrderStatus.Preparing, stored!.Status);
    }

    [Fact]
    public async Task Cancelling_twice_returns_409()
    {
        Assert.Equal(HttpStatusCode.OK, (await CancelAsync()).StatusCode);

        var response = await CancelAsync();

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("Cancelled", await DetailAsync(response));
    }

    [Fact]
    public async Task Cancelled_order_cannot_advance()
    {
        Assert.Equal(HttpStatusCode.OK, (await CancelAsync()).StatusCode);

        var response = await AdvanceAsync("Preparing");

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Contains("Cancelled", await DetailAsync(response));
    }

    [Fact]
    public async Task Unknown_order_404()
    {
        var response = await CancelAsync(int.MaxValue);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
