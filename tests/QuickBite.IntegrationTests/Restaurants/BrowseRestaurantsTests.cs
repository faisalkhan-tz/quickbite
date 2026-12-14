using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using QuickBite.Api.Common;
using QuickBite.Api.Data;
using QuickBite.Api.Restaurants;

namespace QuickBite.IntegrationTests.Restaurants;

[Collection("api")]
public sealed class BrowseRestaurantsTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    private Task<PagedResult<RestaurantSummary>?> ListAsync(string query) =>
        _client.GetFromJsonAsync<PagedResult<RestaurantSummary>>($"/api/restaurants?{query}", TestData.Json);

    // Opening a restaurant gets its own endpoint in US-04; until then set the flag directly.
    private async Task OpenAsync(int restaurantId)
    {
        using var scope = factory.Services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<QuickBiteDbContext>();
        await db.Restaurants.Where(r => r.Id == restaurantId)
            .ExecuteUpdateAsync(s => s.SetProperty(r => r.IsOpen, true));
    }

    [Fact]
    public async Task Filters_by_city_and_open()
    {
        var city = TestData.UniqueCity();
        var open = await TestData.CreateRestaurantAsync(_client, city);
        await TestData.CreateRestaurantAsync(_client, city);
        await TestData.CreateRestaurantAsync(_client, city);
        await TestData.CreateRestaurantAsync(_client);
        await OpenAsync(open.Id);

        var inCity = await ListAsync($"city={city}");
        var openInCity = await ListAsync($"city={city}&isOpen=true");
        var closedInCity = await ListAsync($"city={city}&isOpen=false");

        Assert.Equal(3, inCity!.TotalCount);
        Assert.All(inCity.Items, r => Assert.Equal(city, r.City));
        Assert.Equal([open.Id], openInCity!.Items.Select(r => r.Id));
        Assert.Equal(2, closedInCity!.TotalCount);
    }

    [Fact]
    public async Task City_filter_ignores_case()
    {
        var city = TestData.UniqueCity();
        await TestData.CreateRestaurantAsync(_client, city);

        var result = await ListAsync($"city={city.ToUpperInvariant()}");

        Assert.Equal(1, result!.TotalCount);
    }

    [Theory]
    [InlineData("%25")] // "%"
    [InlineData("_")]
    public async Task City_filter_treats_wildcard_characters_literally(string city)
    {
        await TestData.CreateRestaurantAsync(_client);

        var result = await ListAsync($"city={city}");

        Assert.Equal(0, result!.TotalCount);
    }

    [Fact]
    public async Task Sorts_by_name_desc()
    {
        var city = TestData.UniqueCity();
        foreach (var name in new[] { "A", "C", "B" })
            await TestData.CreateRestaurantAsync(_client, city, name);

        var result = await ListAsync($"city={city}&sortBy=name&sortDir=desc");

        Assert.Equal(["C", "B", "A"], result!.Items.Select(r => r.Name));
    }

    [Fact]
    public async Task Sorts_by_name_asc_by_default()
    {
        var city = TestData.UniqueCity();
        foreach (var name in new[] { "B", "C", "A" })
            await TestData.CreateRestaurantAsync(_client, city, name);

        var result = await ListAsync($"city={city}");

        Assert.Equal(["A", "B", "C"], result!.Items.Select(r => r.Name));
    }

    [Fact]
    public async Task Sorts_by_joinedAt_in_both_directions()
    {
        var city = TestData.UniqueCity();
        var first = await TestData.CreateRestaurantAsync(_client, city, "Zed");
        var second = await TestData.CreateRestaurantAsync(_client, city, "Alpha");
        var third = await TestData.CreateRestaurantAsync(_client, city, "Mid");

        var asc = await ListAsync($"city={city}&sortBy=joinedAt&sortDir=asc");
        var desc = await ListAsync($"city={city}&sortBy=JOINEDAT&sortDir=DESC");

        Assert.Equal([first.Id, second.Id, third.Id], asc!.Items.Select(r => r.Id));
        Assert.Equal([third.Id, second.Id, first.Id], desc!.Items.Select(r => r.Id));
    }

    [Theory]
    [InlineData("sortBy=city")]
    [InlineData("sortDir=sideways")]
    public async Task Rejects_unknown_sort_with_400(string query)
    {
        var response = await _client.GetAsync($"/api/restaurants?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Pages_results()
    {
        var city = TestData.UniqueCity();
        for (var i = 1; i <= 5; i++)
            await TestData.CreateRestaurantAsync(_client, city, $"R{i}");

        var result = await ListAsync($"city={city}&pageSize=2&page=3");

        Assert.Equal(["R5"], result!.Items.Select(r => r.Name));
        Assert.Equal(3, result.Page);
        Assert.Equal(2, result.PageSize);
        Assert.Equal(5, result.TotalCount);
        Assert.Equal(3, result.TotalPages);
    }

    [Theory]
    [InlineData("page=0")]
    [InlineData("page=-1")]
    [InlineData("pageSize=0")]
    [InlineData("pageSize=101")]
    [InlineData("page=abc")]
    public async Task Rejects_paging_out_of_range(string query)
    {
        var response = await _client.GetAsync($"/api/restaurants?{query}");

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }

    [Fact]
    public async Task Unknown_city_gives_empty_page()
    {
        var result = await ListAsync($"city={TestData.UniqueCity()}");

        Assert.Empty(result!.Items);
        Assert.Equal(0, result.TotalCount);
        Assert.Equal(0, result.TotalPages);
    }
}
