using System.Net;
using System.Net.Http.Json;
using QuickBite.Api.Menu;

namespace QuickBite.IntegrationTests.Menu;

[Collection("api")]
public sealed class EditDishTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    private static readonly object NewValues = new
    {
        name = "Butter Chicken",
        description = "Creamy tomato gravy",
        price = 380.25m,
        category = "MainCourse",
    };

    private async Task<DishResponse> CreateDishAsync()
    {
        var restaurant = await TestData.CreateRestaurantAsync(_client);
        return await TestData.CreateDishAsync(_client, restaurant.Id, price: 120m, name: "Tomato Soup", category: DishCategory.Starter);
    }

    private Task<DishResponse?> GetAsync(DishResponse dish) =>
        _client.GetFromJsonAsync<DishResponse>($"/api/restaurants/{dish.RestaurantId}/dishes/{dish.Id}", TestData.Json);

    [Fact]
    public async Task Updates_all_fields()
    {
        var dish = await CreateDishAsync();

        var response = await _client.PutAsJsonAsync($"/api/restaurants/{dish.RestaurantId}/dishes/{dish.Id}", NewValues);

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        var updated = (await response.Content.ReadFromJsonAsync<DishResponse>(TestData.Json))!;
        var expected = new DishResponse(dish.Id, dish.RestaurantId, "Butter Chicken", "Creamy tomato gravy", 380.25m,
            DishCategory.MainCourse, IsAvailable: true, IsVegetarian: false);
        Assert.Equal(expected, updated);
        Assert.Equal(expected, await GetAsync(dish));
    }

    [Fact]
    public async Task Omitting_description_clears_it()
    {
        var restaurant = await TestData.CreateRestaurantAsync(_client);
        var created = await _client.PostAsJsonAsync($"/api/restaurants/{restaurant.Id}/dishes",
            new { name = "Lassi", description = "Sweet yoghurt drink", price = 60m, category = "Beverage" });
        var dish = (await created.Content.ReadFromJsonAsync<DishResponse>(TestData.Json))!;

        var response = await _client.PutAsJsonAsync($"/api/restaurants/{restaurant.Id}/dishes/{dish.Id}",
            new { name = "Lassi", price = 60m, category = "Beverage" });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
        Assert.Null((await GetAsync(dish))!.Description);
    }

    public static TheoryData<object> InvalidValues => new()
    {
        new { name = "Butter Chicken", price = 0m, category = "MainCourse" },
        new { name = "Butter Chicken", price = 10000.01m, category = "MainCourse" },
        new { name = "Butter Chicken", price = 99.999m, category = "MainCourse" },
        new { name = new string('n', 101), price = 380m, category = "MainCourse" },
        new { name = "Butter Chicken", description = new string('d', 501), price = 380m, category = "MainCourse" },
        new { name = "Butter Chicken", price = 380m, category = "Snack" },
        new { name = "", price = 380m, category = "MainCourse" },
    };

    [Theory]
    [MemberData(nameof(InvalidValues))]
    public async Task Applies_same_validation_as_add(object values)
    {
        var dish = await CreateDishAsync();

        var response = await _client.PutAsJsonAsync($"/api/restaurants/{dish.RestaurantId}/dishes/{dish.Id}", values);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal(dish, await GetAsync(dish));
    }

    [Fact]
    public async Task Returns_404_for_unknown_dish()
    {
        var restaurant = await TestData.CreateRestaurantAsync(_client);

        var response = await _client.PutAsJsonAsync($"/api/restaurants/{restaurant.Id}/dishes/999999", NewValues);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    [Fact]
    public async Task Returns_404_when_dish_belongs_to_other_restaurant()
    {
        var dish = await CreateDishAsync();
        var otherRestaurant = await TestData.CreateRestaurantAsync(_client);

        var response = await _client.PutAsJsonAsync($"/api/restaurants/{otherRestaurant.Id}/dishes/{dish.Id}", NewValues);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal(dish, await GetAsync(dish));
    }
}
