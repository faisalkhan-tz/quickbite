using System.Net;
using System.Net.Http.Json;
using System.Text;
using System.Text.Json;

namespace QuickBite.IntegrationTests.Orders;

/// <summary>US-16: cancelling requires a reason, which is stored with the time and shown in the order details.</summary>
[Collection("api")]
public sealed class CancellationReasonTests(ApiFactory factory) : IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateClient();
    private int _orderId;

    public async Task InitializeAsync()
    {
        var restaurantId = (await TestData.CreateRestaurantAsync(_client, open: true)).Id;
        var dish = await TestData.CreateDishAsync(_client, restaurantId, 150m);
        var customer = await TestData.CreateCustomerAsync(_client);
        _orderId = (await TestData.PlaceOrderAsync(_client, customer.Id, restaurantId, (dish.Id, 1))).Id;
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private string CancelUrl => $"/api/orders/{_orderId}/cancel";

    private async Task<JsonElement> OrderAsync() =>
        JsonDocument.Parse(await _client.GetStringAsync($"/api/orders/{_orderId}")).RootElement;

    public static TheoryData<string> InvalidBodies() => new()
    {
        "",                                          // no body at all
        "{}",                                        // no reason
        """{ "reason": null }""",
        """{ "reason": "" }""",
        """{ "reason": "   " }""",
        $$"""{ "reason": "{{new string('x', 251)}}" }""",
        """{ "reason": 42 }""",
    };

    [Theory]
    [MemberData(nameof(InvalidBodies))]
    public async Task Cancel_requires_reason(string body)
    {
        var response = await _client.PostAsync(CancelUrl, new StringContent(body, Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("Placed", (await OrderAsync()).GetProperty("status").GetString());
    }

    [Fact]
    public async Task A_Sprint_1_style_cancel_with_no_body_and_no_content_type_is_400_not_415()
    {
        var response = await _client.PostAsync(CancelUrl, content: null);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("reason", await response.Content.ReadAsStringAsync(), StringComparison.OrdinalIgnoreCase);
        Assert.Equal("Placed", (await OrderAsync()).GetProperty("status").GetString());
    }

    [Fact]
    public async Task A_reason_of_exactly_250_characters_is_accepted()
    {
        var reason = new string('r', 250);

        var response = await _client.PostAsJsonAsync(CancelUrl, new { reason });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Equal(reason, (await OrderAsync()).GetProperty("cancellationReason").GetString());
    }

    [Fact]
    public async Task Stores_and_shows_reason_and_time()
    {
        var before = DateTimeOffset.UtcNow;

        var response = await _client.PostAsJsonAsync(CancelUrl, new { reason = "  Found a closer restaurant  " });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var returned = JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;
        var stored = await OrderAsync();
        foreach (var order in new[] { returned, stored })
        {
            Assert.Equal("Cancelled", order.GetProperty("status").GetString());
            Assert.Equal("Found a closer restaurant", order.GetProperty("cancellationReason").GetString());
            var cancelledAt = order.GetProperty("cancelledAt").GetDateTimeOffset();
            Assert.InRange(cancelledAt, before.AddSeconds(-5), DateTimeOffset.UtcNow.AddSeconds(5));
            Assert.Equal(order.GetProperty("statusChangedAt").GetDateTimeOffset(), cancelledAt);
        }
    }

    [Fact]
    public async Task Non_cancelled_orders_show_nulls()
    {
        var placed = await OrderAsync();
        Assert.Equal(JsonValueKind.Null, placed.GetProperty("cancellationReason").ValueKind);
        Assert.Equal(JsonValueKind.Null, placed.GetProperty("cancelledAt").ValueKind);

        await _client.PatchAsJsonAsync($"/api/orders/{_orderId}/status", new { status = "Preparing" });

        var preparing = await OrderAsync();
        Assert.Equal(JsonValueKind.Null, preparing.GetProperty("cancellationReason").ValueKind);
        Assert.Equal(JsonValueKind.Null, preparing.GetProperty("cancelledAt").ValueKind);
    }

    [Fact]
    public async Task A_late_cancel_with_a_reason_is_still_409()
    {
        await _client.PatchAsJsonAsync($"/api/orders/{_orderId}/status", new { status = "Preparing" });

        var response = await _client.PostAsJsonAsync(CancelUrl, new { reason = "Taking too long" });

        Assert.Equal(HttpStatusCode.Conflict, response.StatusCode);
        Assert.Equal(JsonValueKind.Null, (await OrderAsync()).GetProperty("cancellationReason").ValueKind);
    }
}
