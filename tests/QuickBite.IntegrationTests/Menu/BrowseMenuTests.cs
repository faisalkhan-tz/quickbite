using System.Net;
using System.Net.Http.Json;
using QuickBite.Api.Common;
using QuickBite.Api.Menu;

namespace QuickBite.IntegrationTests.Menu;

[Collection("api")]
public sealed class BrowseMenuTests(ApiFactory factory) : IAsyncLifetime
{
    private readonly HttpClient _client = factory.CreateClient();
    private int _restaurantId;

    /// <summary>
    /// One fresh restaurant per test: Samosa Starter ₹120, Biryani Main ₹250 (unavailable),
    /// Korma Main ₹400, Kulfi Dessert ₹90.
    /// </summary>
    public async Task InitializeAsync()
    {
        _restaurantId = (await TestData.CreateRestaurantAsync(_client)).Id;
        await TestData.CreateDishAsync(_client, _restaurantId, 120m, "Samosa", DishCategory.Starter);
        var biryani = await TestData.CreateDishAsync(_client, _restaurantId, 250m, "Biryani", DishCategory.MainCourse);
        await TestData.CreateDishAsync(_client, _restaurantId, 400m, "Korma", DishCategory.MainCourse);
        await TestData.CreateDishAsync(_client, _restaurantId, 90m, "Kulfi", DishCategory.Dessert);
        await TestData.SetDishAvailabilityAsync(_client, _restaurantId, biryani.Id, false);

        // Another restaurant's dish must never appear in this menu.
        var other = await TestData.CreateRestaurantAsync(_client);
        await TestData.CreateDishAsync(_client, other.Id, 100m, "Other Restaurant Dish", DishCategory.Starter);
    }

    public Task DisposeAsync() => Task.CompletedTask;

    private async Task<PagedResult<DishResponse>> MenuAsync(string query = "") =>
        (await _client.GetFromJsonAsync<PagedResult<DishResponse>>($"/api/restaurants/{_restaurantId}/dishes?{query}", TestData.Json))!;

    [Fact]
    public async Task Lists_the_whole_menu_by_name_by_default()
    {
        var menu = await MenuAsync();

        Assert.Equal(["Biryani", "Korma", "Kulfi", "Samosa"], menu.Items.Select(d => d.Name));
        Assert.All(menu.Items, d => Assert.Equal(_restaurantId, d.RestaurantId));
        Assert.Equal(4, menu.TotalCount);
    }

    [Theory]
    [InlineData("category=MainCourse")]
    [InlineData("category=maincourse")]
    public async Task Filters_by_category(string query)
    {
        var menu = await MenuAsync(query);

        Assert.Equal(["Biryani", "Korma"], menu.Items.Select(d => d.Name));
    }

    [Fact]
    public async Task Filters_by_max_price_inclusive()
    {
        var menu = await MenuAsync("maxPrice=250");

        Assert.Equal(["Biryani", "Kulfi", "Samosa"], menu.Items.Select(d => d.Name));
    }

    [Fact]
    public async Task Filters_available_only()
    {
        var menu = await MenuAsync("availableOnly=true");

        Assert.Equal(["Korma", "Kulfi", "Samosa"], menu.Items.Select(d => d.Name));
        Assert.All(menu.Items, d => Assert.True(d.IsAvailable));
    }

    [Fact]
    public async Task Combines_filters()
    {
        var menu = await MenuAsync("category=MainCourse&maxPrice=400&availableOnly=true");

        Assert.Equal(["Korma"], menu.Items.Select(d => d.Name));
    }

    [Fact]
    public async Task Sorts_by_price_desc()
    {
        var menu = await MenuAsync("sortBy=price&sortDir=desc");

        Assert.Equal([400m, 250m, 120m, 90m], menu.Items.Select(d => d.Price));
    }

    [Fact]
    public async Task Sorts_by_price_asc()
    {
        var menu = await MenuAsync("sortBy=PRICE");

        Assert.Equal([90m, 120m, 250m, 400m], menu.Items.Select(d => d.Price));
    }

    [Fact]
    public async Task Sorts_by_name_desc()
    {
        var menu = await MenuAsync("sortBy=name&sortDir=desc");

        Assert.Equal(["Samosa", "Kulfi", "Korma", "Biryani"], menu.Items.Select(d => d.Name));
    }

    [Theory]
    [InlineData("sortBy=category")]
    [InlineData("sortDir=up")]
    [InlineData("category=Snack")]
    [InlineData("category=7")]
    [InlineData("maxPrice=-1")]
    [InlineData("maxPrice=abc")]
    [InlineData("page=0")]
    [InlineData("pageSize=101")]
    public async Task Rejects_invalid_query_with_400(string query)
    {
        var response = await _client.GetAsync($"/api/restaurants/{_restaurantId}/dishes?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Pages_with_totals()
    {
        var firstPage = await MenuAsync("pageSize=3");
        var secondPage = await MenuAsync("pageSize=3&page=2");

        Assert.Equal(3, firstPage.Items.Count);
        Assert.Equal(4, firstPage.TotalCount);
        Assert.Equal(2, firstPage.TotalPages);
        Assert.Equal(["Samosa"], secondPage.Items.Select(d => d.Name));
    }

    [Fact]
    public async Task Restaurant_with_no_dishes_has_an_empty_menu()
    {
        var empty = await TestData.CreateRestaurantAsync(_client);

        var menu = await _client.GetFromJsonAsync<PagedResult<DishResponse>>($"/api/restaurants/{empty.Id}/dishes", TestData.Json);

        Assert.Empty(menu!.Items);
        Assert.Equal(0, menu.TotalCount);
    }

    [Fact]
    public async Task Returns_404_for_unknown_restaurant()
    {
        var response = await _client.GetAsync("/api/restaurants/999999/dishes");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }
}
