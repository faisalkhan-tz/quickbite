using System.Net;
using System.Net.Http.Json;
using QuickBite.Api.Menu;
using QuickBite.Api.Orders;

namespace QuickBite.IntegrationTests.Orders;

[Collection("api")]
public sealed class ViewOrderTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    private Task<OrderDetailsResponse?> GetOrderAsync(int id) =>
        _client.GetFromJsonAsync<OrderDetailsResponse>($"/api/orders/{id}", TestData.Json);

    [Fact]
    public async Task Returns_full_details()
    {
        var restaurant = await TestData.CreateRestaurantAsync(_client, name: "Coastal Curry", open: true);
        var fish = await TestData.CreateDishAsync(_client, restaurant.Id, 320.50m, "Fish Curry", DishCategory.MainCourse);
        var rice = await TestData.CreateDishAsync(_client, restaurant.Id, 60m, "Steamed Rice", DishCategory.MainCourse);
        var customer = await TestData.CreateCustomerAsync(_client, "Ravi Kumar");
        var placed = await TestData.PlaceOrderAsync(_client, customer.Id, restaurant.Id, (fish.Id, 1), (rice.Id, 2));

        var order = await GetOrderAsync(placed.Id);

        Assert.NotNull(order);
        Assert.Equal(OrderStatus.Placed, order.Status);
        Assert.Equal("Coastal Curry", order.RestaurantName);
        Assert.Equal("Ravi Kumar", order.CustomerName);
        Assert.Equal(placed.PlacedAt, order.PlacedAt);
        Assert.Equal(
            [
                new OrderLineResponse(fish.Id, "Fish Curry", 320.50m, 1, 320.50m),
                new OrderLineResponse(rice.Id, "Steamed Rice", 60.00m, 2, 120.00m),
            ],
            order.Items);
        Assert.Equal(440.50m, order.Subtotal);
        Assert.Equal(40.00m, order.DeliveryFee); // below ₹500
        Assert.Equal(480.50m, order.Total);
    }

    [Fact]
    public async Task Details_match_what_placing_the_order_returned()
    {
        var restaurant = await TestData.CreateRestaurantAsync(_client, open: true);
        var dish = await TestData.CreateDishAsync(_client, restaurant.Id, 99.99m);
        var customer = await TestData.CreateCustomerAsync(_client);
        var placed = await TestData.PlaceOrderAsync(_client, customer.Id, restaurant.Id, (dish.Id, 3));

        var order = await GetOrderAsync(placed.Id);

        Assert.Equivalent(placed, order, strict: true);
    }

    [Fact]
    public async Task Returns_404_for_unknown_order()
    {
        var response = await _client.GetAsync("/api/orders/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Order_details_keep_original_dish_name_and_price_after_edit()
    {
        var restaurant = await TestData.CreateRestaurantAsync(_client, open: true);
        var dish = await TestData.CreateDishAsync(_client, restaurant.Id, 180m, "Masala Dosa", DishCategory.MainCourse);
        var customer = await TestData.CreateCustomerAsync(_client);
        var placed = await TestData.PlaceOrderAsync(_client, customer.Id, restaurant.Id, (dish.Id, 2));

        var edit = await _client.PutAsJsonAsync($"/api/restaurants/{restaurant.Id}/dishes/{dish.Id}",
            new { name = "Ghee Roast Dosa", price = 260m, category = "MainCourse" });
        edit.EnsureSuccessStatusCode();
        await TestData.SetDishAvailabilityAsync(_client, restaurant.Id, dish.Id, false);

        var order = await GetOrderAsync(placed.Id);

        var line = Assert.Single(order!.Items);
        Assert.Equal("Masala Dosa", line.DishName);
        Assert.Equal(180.00m, line.UnitPrice);
        Assert.Equal(360.00m, line.LineTotal);
        Assert.Equal((360.00m, 40.00m, 400.00m), (order.Subtotal, order.DeliveryFee, order.Total));
    }

    [Fact]
    public async Task Fetches_in_single_query()
    {
        var restaurant = await TestData.CreateRestaurantAsync(_client, open: true);
        var customer = await TestData.CreateCustomerAsync(_client);
        var lines = new List<(int, int)>();
        for (var i = 0; i < 5; i++)
            lines.Add(((await TestData.CreateDishAsync(_client, restaurant.Id)).Id, 1));
        var placed = await TestData.PlaceOrderAsync(_client, customer.Id, restaurant.Id, [.. lines]);

        factory.Queries.Reset();
        var order = await GetOrderAsync(placed.Id);
        var queries = factory.Queries.Count;

        Assert.Equal(5, order!.Items.Count);
        Assert.Equal(1, queries);
    }
}
