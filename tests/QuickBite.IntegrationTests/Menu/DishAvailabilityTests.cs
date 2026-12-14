using System.Net;
using System.Net.Http.Json;
using QuickBite.Api.Menu;

namespace QuickBite.IntegrationTests.Menu;

[Collection("api")]
public sealed class DishAvailabilityTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    private Task<HttpResponseMessage> SetAvailabilityAsync(int restaurantId, int dishId, object body) =>
        _client.PatchAsJsonAsync($"/api/restaurants/{restaurantId}/dishes/{dishId}/availability", body);

    private Task<DishResponse?> GetAsync(DishResponse dish) =>
        _client.GetFromJsonAsync<DishResponse>($"/api/restaurants/{dish.RestaurantId}/dishes/{dish.Id}", TestData.Json);

    [Fact]
    public async Task Toggles_dish_availability()
    {
        var restaurant = await TestData.CreateRestaurantAsync(_client);
        var dish = await TestData.CreateDishAsync(_client, restaurant.Id);

        var offSale = await SetAvailabilityAsync(restaurant.Id, dish.Id, new { isAvailable = false });
        Assert.Equal(HttpStatusCode.OK, offSale.StatusCode);
        Assert.False((await offSale.Content.ReadFromJsonAsync<DishResponse>(TestData.Json))!.IsAvailable);
        Assert.False((await GetAsync(dish))!.IsAvailable);

        var backOnSale = await SetAvailabilityAsync(restaurant.Id, dish.Id, new { isAvailable = true });
        Assert.Equal(HttpStatusCode.OK, backOnSale.StatusCode);
        Assert.True((await GetAsync(dish))!.IsAvailable);
    }

    [Fact]
    public async Task Taking_a_dish_off_sale_keeps_its_other_fields()
    {
        var restaurant = await TestData.CreateRestaurantAsync(_client);
        var dish = await TestData.CreateDishAsync(_client, restaurant.Id, price: 199.99m, name: "Gulab Jamun", category: DishCategory.Dessert);

        await SetAvailabilityAsync(restaurant.Id, dish.Id, new { isAvailable = false });

        Assert.Equal(dish with { IsAvailable = false }, await GetAsync(dish));
    }

    [Fact]
    public async Task Off_sale_dishes_are_not_counted_as_available()
    {
        var restaurant = await TestData.CreateRestaurantAsync(_client);
        var dish = await TestData.CreateDishAsync(_client, restaurant.Id);
        await TestData.CreateDishAsync(_client, restaurant.Id);

        await TestData.SetDishAvailabilityAsync(_client, restaurant.Id, dish.Id, false);

        var details = await _client.GetFromJsonAsync<QuickBite.Api.Restaurants.RestaurantResponse>(
            $"/api/restaurants/{restaurant.Id}", TestData.Json);
        Assert.Equal(1, details!.AvailableDishCount);
    }

    [Fact]
    public async Task Dish_toggle_404_for_wrong_restaurant()
    {
        var owner = await TestData.CreateRestaurantAsync(_client);
        var other = await TestData.CreateRestaurantAsync(_client);
        var dish = await TestData.CreateDishAsync(_client, owner.Id);

        var response = await SetAvailabilityAsync(other.Id, dish.Id, new { isAvailable = false });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.True((await GetAsync(dish))!.IsAvailable);
    }

    [Fact]
    public async Task Unknown_dish_returns_404()
    {
        var restaurant = await TestData.CreateRestaurantAsync(_client);

        var response = await SetAvailabilityAsync(restaurant.Id, 999_999, new { isAvailable = false });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Missing_flag_returns_400()
    {
        var restaurant = await TestData.CreateRestaurantAsync(_client);
        var dish = await TestData.CreateDishAsync(_client, restaurant.Id);

        var response = await SetAvailabilityAsync(restaurant.Id, dish.Id, new { });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
