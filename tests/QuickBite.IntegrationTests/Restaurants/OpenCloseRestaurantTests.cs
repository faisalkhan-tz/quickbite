using System.Net;
using System.Net.Http.Json;
using QuickBite.Api.Common;
using QuickBite.Api.Restaurants;

namespace QuickBite.IntegrationTests.Restaurants;

[Collection("api")]
public sealed class OpenCloseRestaurantTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    private Task<HttpResponseMessage> SetStatusAsync(int restaurantId, object body) =>
        _client.PatchAsJsonAsync($"/api/restaurants/{restaurantId}/status", body);

    [Fact]
    public async Task Opens_and_closes()
    {
        var restaurant = await TestData.CreateRestaurantAsync(_client);

        var opened = await SetStatusAsync(restaurant.Id, new { isOpen = true });
        Assert.Equal(HttpStatusCode.OK, opened.StatusCode);
        Assert.True((await opened.Content.ReadFromJsonAsync<RestaurantResponse>(TestData.Json))!.IsOpen);
        Assert.True((await _client.GetFromJsonAsync<RestaurantResponse>($"/api/restaurants/{restaurant.Id}", TestData.Json))!.IsOpen);

        var closed = await SetStatusAsync(restaurant.Id, new { isOpen = false });
        Assert.Equal(HttpStatusCode.OK, closed.StatusCode);
        Assert.False((await closed.Content.ReadFromJsonAsync<RestaurantResponse>(TestData.Json))!.IsOpen);
        Assert.False((await _client.GetFromJsonAsync<RestaurantResponse>($"/api/restaurants/{restaurant.Id}", TestData.Json))!.IsOpen);
    }

    [Fact]
    public async Task Setting_the_same_status_twice_is_fine()
    {
        var restaurant = await TestData.CreateRestaurantAsync(_client);

        var response = await SetStatusAsync(restaurant.Id, new { isOpen = false });

        Assert.Equal(HttpStatusCode.OK, response.StatusCode);
    }

    [Fact]
    public async Task Closed_restaurant_still_listed()
    {
        var city = TestData.UniqueCity();
        var restaurant = await TestData.CreateRestaurantAsync(_client, city, open: true);
        await SetStatusAsync(restaurant.Id, new { isOpen = false });

        var list = await _client.GetFromJsonAsync<PagedResult<RestaurantSummary>>($"/api/restaurants?city={city}", TestData.Json);

        var listed = Assert.Single(list!.Items);
        Assert.Equal(restaurant.Id, listed.Id);
        Assert.False(listed.IsOpen);
    }

    [Fact]
    public async Task Unknown_restaurant_returns_404()
    {
        var response = await SetStatusAsync(999_999, new { isOpen = true });

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
    }

    public static TheoryData<object> InvalidBodies => new()
    {
        new { },
        new { isOpen = (bool?)null },
        new { isOpen = "yes" },
    };

    [Theory]
    [MemberData(nameof(InvalidBodies))]
    public async Task Missing_or_invalid_flag_returns_400(object body)
    {
        var restaurant = await TestData.CreateRestaurantAsync(_client);

        var response = await SetStatusAsync(restaurant.Id, body);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
    }
}
