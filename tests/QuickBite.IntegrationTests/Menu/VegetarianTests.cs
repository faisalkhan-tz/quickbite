using System.Net;
using System.Net.Http.Json;
using System.Text.Json;

namespace QuickBite.IntegrationTests.Menu;

/// <summary>US-15: dishes can be marked vegetarian, and the menu shows and filters by it.</summary>
[Collection("api")]
public sealed class VegetarianTests(ApiFactory factory) : IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateClient();
    private int _restaurantId;

    public async Task InitializeAsync() => _restaurantId = (await TestData.CreateRestaurantAsync(_client)).Id;

    public Task DisposeAsync() => Task.CompletedTask;

    private string Dishes => $"/api/restaurants/{_restaurantId}/dishes";

    private static async Task<JsonElement> BodyAsync(HttpResponseMessage response) =>
        JsonDocument.Parse(await response.Content.ReadAsStringAsync()).RootElement;

    private async Task<JsonElement> AddAsync(object dish)
    {
        var response = await _client.PostAsJsonAsync(Dishes, dish);
        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        return await BodyAsync(response);
    }

    [Fact]
    public async Task Add_and_edit_can_set_vegetarian()
    {
        var added = await AddAsync(new { name = "Dal Makhani", price = 220m, category = "MainCourse", isVegetarian = true });
        Assert.True(added.GetProperty("isVegetarian").GetBoolean());

        var id = added.GetProperty("id").GetInt32();
        var edited = await _client.PutAsJsonAsync($"{Dishes}/{id}",
            new { name = "Dal Makhani", price = 220m, category = "MainCourse", isVegetarian = false });

        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        Assert.False((await BodyAsync(edited)).GetProperty("isVegetarian").GetBoolean());
        var stored = await BodyAsync(await _client.GetAsync($"{Dishes}/{id}"));
        Assert.False(stored.GetProperty("isVegetarian").GetBoolean());
    }

    [Fact]
    public async Task A_dish_added_without_the_flag_is_not_vegetarian()
    {
        var added = await AddAsync(new { name = "Chicken 65", price = 260m, category = "Starter" });

        Assert.False(added.GetProperty("isVegetarian").GetBoolean());
    }

    [Fact]
    public async Task Editing_without_the_flag_keeps_it_so_older_clients_do_not_erase_it()
    {
        var added = await AddAsync(new { name = "Veg Biryani", price = 240m, category = "MainCourse", isVegetarian = true });
        var id = added.GetProperty("id").GetInt32();

        var edited = await _client.PutAsJsonAsync($"{Dishes}/{id}",
            new { name = "Veg Dum Biryani", price = 260m, category = "MainCourse" });

        Assert.Equal(HttpStatusCode.OK, edited.StatusCode);
        var body = await BodyAsync(edited);
        Assert.Equal("Veg Dum Biryani", body.GetProperty("name").GetString());
        Assert.True(body.GetProperty("isVegetarian").GetBoolean());
    }

    [Fact]
    public async Task Menu_shows_vegetarian_and_filters_to_vegetarian_only()
    {
        await AddAsync(new { name = "Paneer Butter Masala", price = 280m, category = "MainCourse", isVegetarian = true });
        await AddAsync(new { name = "Mutton Rogan Josh", price = 380m, category = "MainCourse", isVegetarian = false });
        await AddAsync(new { name = "Mango Lassi", price = 90m, category = "Beverage", isVegetarian = true });

        var menu = await BodyAsync(await _client.GetAsync(Dishes));
        var all = menu.GetProperty("items").EnumerateArray()
            .ToDictionary(d => d.GetProperty("name").GetString()!, d => d.GetProperty("isVegetarian").GetBoolean());
        Assert.Equal(3, all.Count);
        Assert.False(all["Mutton Rogan Josh"]);
        Assert.True(all["Mango Lassi"]);

        var vegOnly = await BodyAsync(await _client.GetAsync($"{Dishes}?vegetarianOnly=true&sortBy=price"));
        Assert.Equal(2, vegOnly.GetProperty("totalCount").GetInt32());
        Assert.Equal(["Mango Lassi", "Paneer Butter Masala"],
            vegOnly.GetProperty("items").EnumerateArray().Select(d => d.GetProperty("name").GetString()));
    }

    [Fact]
    public async Task VegetarianOnly_that_is_not_a_boolean_is_400()
    {
        var response = await _client.GetAsync($"{Dishes}?vegetarianOnly=maybe");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
