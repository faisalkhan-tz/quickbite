using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Microsoft.AspNetCore.Hosting;
using QuickBite.Api.Customers;
using QuickBite.Api.Menu;
using QuickBite.Api.Orders;
using QuickBite.Api.Restaurants;

namespace QuickBite.IntegrationTests.Orders;

[Collection("api")]
public sealed class PlaceOrderTests(ApiFactory factory) : IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateClient();
    private RestaurantResponse _restaurant = null!;
    private DishResponse _dishA = null!; // ₹200
    private DishResponse _dishB = null!; // ₹150
    private CustomerResponse _customer = null!;

    public async Task InitializeAsync()
    {
        _restaurant = await TestData.CreateRestaurantAsync(_client, name: "Spice Hub", open: true);
        _dishA = await TestData.CreateDishAsync(_client, _restaurant.Id, 200m, "Paneer Tikka", DishCategory.Starter);
        _dishB = await TestData.CreateDishAsync(_client, _restaurant.Id, 150m, "Garlic Naan", DishCategory.MainCourse);
        _customer = await TestData.CreateCustomerAsync(_client, "Asha Rao");
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private Task<HttpResponseMessage> PlaceAsync(object body) => _client.PostAsJsonAsync("/api/orders", body);

    private object Order(params (int dishId, int quantity)[] lines) => new
    {
        customerId = _customer.Id,
        restaurantId = _restaurant.Id,
        items = lines.Select(l => new { l.dishId, l.quantity }).ToArray(),
    };

    private static async Task<JsonElement> ProblemAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    [Fact]
    public async Task Places_order_with_snapshot_and_pricing()
    {
        var response = await PlaceAsync(Order((_dishA.Id, 1), (_dishB.Id, 2)));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var order = (await response.Content.ReadFromJsonAsync<OrderDetailsResponse>(TestData.Json))!;
        Assert.True(order.Id > 0);
        Assert.EndsWith($"/api/orders/{order.Id}", response.Headers.Location?.ToString());
        Assert.Equal(OrderStatus.Placed, order.Status);
        Assert.Equal(_customer.Id, order.CustomerId);
        Assert.Equal("Asha Rao", order.CustomerName);
        Assert.Equal(_restaurant.Id, order.RestaurantId);
        Assert.Equal("Spice Hub", order.RestaurantName);
        Assert.Equal(
            [
                new OrderLineResponse(_dishA.Id, "Paneer Tikka", 200.00m, 1, 200.00m),
                new OrderLineResponse(_dishB.Id, "Garlic Naan", 150.00m, 2, 300.00m),
            ],
            order.Items);
        Assert.Equal(500.00m, order.Subtotal);
        Assert.Equal(0.00m, order.DeliveryFee);
        Assert.Equal(500.00m, order.Total);
        Assert.InRange(order.PlacedAt, DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddMinutes(1));
        Assert.Equal(order.PlacedAt, order.StatusChangedAt);
    }

    [Fact]
    public async Task Charges_fee_below_threshold()
    {
        var response = await PlaceAsync(Order((_dishA.Id, 1)));

        var order = (await response.Content.ReadFromJsonAsync<OrderDetailsResponse>(TestData.Json))!;
        Assert.Equal(200.00m, order.Subtotal);
        Assert.Equal(40.00m, order.DeliveryFee);
        Assert.Equal(240.00m, order.Total);
    }

    [Fact]
    public async Task Charges_fee_at_499_99_and_not_at_500()
    {
        var restaurant = await TestData.CreateRestaurantAsync(_client, open: true);
        var cheap = await TestData.CreateDishAsync(_client, restaurant.Id, 499.99m);
        var exact = await TestData.CreateDishAsync(_client, restaurant.Id, 500m);

        var below = await TestData.PlaceOrderAsync(_client, _customer.Id, restaurant.Id, (cheap.Id, 1));
        var atThreshold = await TestData.PlaceOrderAsync(_client, _customer.Id, restaurant.Id, (exact.Id, 1));

        Assert.Equal((40.00m, 539.99m), (below.DeliveryFee, below.Total));
        Assert.Equal((0.00m, 500.00m), (atThreshold.DeliveryFee, atThreshold.Total));
    }

    [Fact]
    public async Task Money_in_the_response_always_has_two_decimal_places()
    {
        var free = await PlaceAsync(Order((_dishA.Id, 1), (_dishB.Id, 2)));   // fee 0
        var charged = await PlaceAsync(Order((_dishA.Id, 1)));                // fee 40

        Assert.Contains("\"deliveryFee\":0.00", await free.Content.ReadAsStringAsync());
        Assert.Contains("\"deliveryFee\":40.00", await charged.Content.ReadAsStringAsync());
        Assert.Contains("\"total\":240.00", await charged.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Delivery_fee_and_threshold_come_from_configuration()
    {
        using var configured = factory.WithWebHostBuilder(builder => builder
            .UseSetting("Delivery:Fee", "25")
            .UseSetting("Delivery:FreeFromSubtotal", "300"));
        var client = configured.CreateClient();

        var below = await client.PostAsJsonAsync("/api/orders", Order((_dishB.Id, 1)));   // ₹150
        var above = await client.PostAsJsonAsync("/api/orders", Order((_dishB.Id, 2)));   // ₹300

        Assert.Equal(25m, (await below.Content.ReadFromJsonAsync<OrderDetailsResponse>(TestData.Json))!.DeliveryFee);
        Assert.Equal(0m, (await above.Content.ReadFromJsonAsync<OrderDetailsResponse>(TestData.Json))!.DeliveryFee);
    }

    [Fact]
    public async Task Rejects_empty_order()
    {
        var response = await PlaceAsync(Order());

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Rejects_a_null_order_line()
    {
        var response = await _client.PostAsync("/api/orders", new StringContent(
            $$"""{ "customerId": 1, "restaurantId": 1, "items": [ null, { "dishId": {{_dishA.Id}}, "quantity": 1 } ] }""",
            System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Rejects_more_than_20_dishes()
    {
        var lines = Enumerable.Range(1, 21).Select(i => (dishId: 100_000 + i, quantity: 1)).ToArray();

        var response = await PlaceAsync(Order(lines));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    public async Task Rejects_quantity_outside_1_to_10(int quantity)
    {
        var response = await PlaceAsync(Order((_dishA.Id, quantity)));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Rejects_the_same_dish_twice()
    {
        var response = await PlaceAsync(Order((_dishA.Id, 1), (_dishA.Id, 2)));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Contains("increase its quantity", await response.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Rejects_missing_customer_restaurant_or_items()
    {
        var noCustomer = await PlaceAsync(new { restaurantId = _restaurant.Id, items = new[] { new { dishId = _dishA.Id, quantity = 1 } } });
        var noItems = await PlaceAsync(new { customerId = _customer.Id, restaurantId = _restaurant.Id });

        Assert.Equal(HttpStatusCode.BadRequest, noCustomer.StatusCode);
        Assert.Equal(HttpStatusCode.BadRequest, noItems.StatusCode);
    }

    [Fact]
    public async Task Unknown_customer_returns_404()
    {
        var response = await PlaceAsync(new
        {
            customerId = 999_999, restaurantId = _restaurant.Id, items = new[] { new { dishId = _dishA.Id, quantity = 1 } },
        });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Unknown_restaurant_returns_404()
    {
        var response = await PlaceAsync(new
        {
            customerId = _customer.Id, restaurantId = 999_999, items = new[] { new { dishId = _dishA.Id, quantity = 1 } },
        });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Closed_restaurant_returns_422_saying_closed()
    {
        await TestData.SetRestaurantOpenAsync(_client, _restaurant.Id, false);

        var response = await PlaceAsync(Order((_dishA.Id, 1)));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Contains("closed", (await ProblemAsync(response)).GetProperty("detail").GetString());
    }

    [Fact]
    public async Task Dish_from_other_restaurant_or_unavailable_returns_422_naming_dishes()
    {
        var otherRestaurant = await TestData.CreateRestaurantAsync(_client, open: true);
        var foreignDish = await TestData.CreateDishAsync(_client, otherRestaurant.Id);
        await TestData.SetDishAvailabilityAsync(_client, _restaurant.Id, _dishB.Id, false);

        var response = await PlaceAsync(Order((_dishA.Id, 1), (_dishB.Id, 1), (foreignDish.Id, 1)));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        var problem = await ProblemAsync(response);
        Assert.Equal(
            new[] { _dishB.Id, foreignDish.Id }.Order(),
            problem.GetProperty("problemDishIds").EnumerateArray().Select(e => e.GetInt32()).Order());
        var detail = problem.GetProperty("detail").GetString()!;
        Assert.Contains(_dishB.Id.ToString(), detail);
        Assert.Contains(foreignDish.Id.ToString(), detail);
    }

    [Fact]
    public async Task Nonexistent_dish_id_returns_422_naming_it()
    {
        var response = await PlaceAsync(Order((_dishA.Id, 1), (987_654, 1)));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, response.StatusCode);
        Assert.Equal([987_654], (await ProblemAsync(response)).GetProperty("problemDishIds").EnumerateArray().Select(e => e.GetInt32()));
    }

    [Fact]
    public async Task Rejected_order_is_not_saved()
    {
        await TestData.SetRestaurantOpenAsync(_client, _restaurant.Id, false);
        await PlaceAsync(Order((_dishA.Id, 1)));
        await TestData.SetRestaurantOpenAsync(_client, _restaurant.Id, true);

        var placed = await TestData.PlaceOrderAsync(_client, _customer.Id, _restaurant.Id, (_dishA.Id, 1));
        var fetched = await _client.GetFromJsonAsync<OrderDetailsResponse>($"/api/orders/{placed.Id}", TestData.Json);

        Assert.Equal(placed.Id, fetched!.Id);
    }
}
