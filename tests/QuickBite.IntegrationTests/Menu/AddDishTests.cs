using System.Net;
using System.Net.Http.Json;
using QuickBite.Api.Menu;

namespace QuickBite.IntegrationTests.Menu;

[Collection("api")]
public sealed class AddDishTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    private async Task<HttpResponseMessage> PostDishAsync(object dish, int? restaurantId = null)
    {
        restaurantId ??= (await TestData.CreateRestaurantAsync(_client)).Id;
        return await _client.PostAsJsonAsync($"/api/restaurants/{restaurantId}/dishes", dish);
    }

    private static object ValidDish(
        decimal price = 250m, string name = "Paneer Tikka", string? description = "Smoky cottage cheese", string category = "Starter") =>
        new { name, description, price, category };

    [Fact]
    public async Task Adds_available_dish()
    {
        var restaurant = await TestData.CreateRestaurantAsync(_client);

        var response = await PostDishAsync(ValidDish(), restaurant.Id);

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var dish = (await response.Content.ReadFromJsonAsync<DishResponse>(TestData.Json))!;
        Assert.True(dish.Id > 0);
        Assert.Equal(restaurant.Id, dish.RestaurantId);
        Assert.Equal("Paneer Tikka", dish.Name);
        Assert.Equal("Smoky cottage cheese", dish.Description);
        Assert.Equal(250.00m, dish.Price);
        Assert.Equal(DishCategory.Starter, dish.Category);
        Assert.True(dish.IsAvailable);
        Assert.EndsWith($"/api/restaurants/{restaurant.Id}/dishes/{dish.Id}", response.Headers.Location?.ToString());

        var fetched = await _client.GetFromJsonAsync<DishResponse>(response.Headers.Location, TestData.Json);
        Assert.Equal(dish, fetched);
    }

    [Theory]
    [InlineData("Starter", DishCategory.Starter)]
    [InlineData("MainCourse", DishCategory.MainCourse)]
    [InlineData("Dessert", DishCategory.Dessert)]
    [InlineData("Beverage", DishCategory.Beverage)]
    public async Task Accepts_every_category(string category, DishCategory expected)
    {
        var response = await PostDishAsync(ValidDish(category: category));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(expected, (await response.Content.ReadFromJsonAsync<DishResponse>(TestData.Json))!.Category);
    }

    [Theory]
    [InlineData("0")]
    [InlineData("-1")]
    [InlineData("10000.01")]
    [InlineData("99.999")]
    public async Task Rejects_invalid_price(string price)
    {
        var response = await PostDishAsync(ValidDish(decimal.Parse(price)));

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Theory]
    [InlineData("0.01")]
    [InlineData("10000")]
    public async Task Accepts_price_at_the_limits(string price)
    {
        var response = await PostDishAsync(ValidDish(decimal.Parse(price)));

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        Assert.Equal(decimal.Parse(price), (await response.Content.ReadFromJsonAsync<DishResponse>(TestData.Json))!.Price);
    }

    public static TheoryData<object> InvalidDishes => new()
    {
        new { name = "Tea", price = 30m, category = "Snack" },
        new { name = "Tea", price = 30m, category = 7 },
        new { name = "Tea", price = 30m },
        new { name = "Tea", category = "Beverage" },
        new { name = "", price = 30m, category = "Beverage" },
        new { price = 30m, category = "Beverage" },
        new { name = new string('n', 101), price = 30m, category = "Beverage" },
        new { name = "Tea", description = new string('d', 501), price = 30m, category = "Beverage" },
    };

    [Theory]
    [MemberData(nameof(InvalidDishes))]
    public async Task Rejects_invalid_dish_with_400(object dish)
    {
        var response = await PostDishAsync(dish);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Description_is_optional_and_length_limits_are_inclusive()
    {
        var withoutDescription = await PostDishAsync(new { name = "Tea", price = 30m, category = "Beverage" });
        var atLimits = await PostDishAsync(ValidDish(name: new string('n', 100), description: new string('d', 500)));

        Assert.Equal(HttpStatusCode.Created, withoutDescription.StatusCode);
        Assert.Null((await withoutDescription.Content.ReadFromJsonAsync<DishResponse>(TestData.Json))!.Description);
        Assert.Equal(HttpStatusCode.Created, atLimits.StatusCode);
    }

    [Fact]
    public async Task Returns_404_for_unknown_restaurant()
    {
        var response = await PostDishAsync(ValidDish(), restaurantId: 999_999);

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Get_dish_through_another_restaurant_returns_404()
    {
        var owner = await TestData.CreateRestaurantAsync(_client);
        var other = await TestData.CreateRestaurantAsync(_client);
        var dish = await TestData.CreateDishAsync(_client, owner.Id);

        var response = await _client.GetAsync($"/api/restaurants/{other.Id}/dishes/{dish.Id}");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }
}
