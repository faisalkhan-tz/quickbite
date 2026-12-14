using System.Net;
using System.Net.Http.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using QuickBite.Api.Data;
using QuickBite.Api.Restaurants;

namespace QuickBite.IntegrationTests.Restaurants;

[Collection("api")]
public sealed class ViewRestaurantTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Shows_details_with_available_dish_count()
    {
        var restaurant = await TestData.CreateRestaurantAsync(_client, city: "Mumbai", name: "Coastal Curry");
        await TestData.CreateDishAsync(_client, restaurant.Id);
        await TestData.CreateDishAsync(_client, restaurant.Id);
        var soldOut = await TestData.CreateDishAsync(_client, restaurant.Id);
        var elsewhere = await TestData.CreateRestaurantAsync(_client);
        await TestData.CreateDishAsync(_client, elsewhere.Id);

        // Taking a dish off sale gets its own endpoint in US-07; until then set the flag directly.
        using (var scope = factory.Services.CreateScope())
        {
            var db = scope.ServiceProvider.GetRequiredService<QuickBiteDbContext>();
            await db.Dishes.Where(d => d.Id == soldOut.Id)
                .ExecuteUpdateAsync(s => s.SetProperty(d => d.IsAvailable, false));
        }

        var details = await _client.GetFromJsonAsync<RestaurantResponse>($"/api/restaurants/{restaurant.Id}", TestData.Json);

        Assert.Equal("Coastal Curry", details!.Name);
        Assert.Equal("Mumbai", details.City);
        Assert.False(details.IsOpen);
        Assert.Equal(2, details.AvailableDishCount);
    }

    [Fact]
    public async Task Restaurant_without_dishes_has_zero_available()
    {
        var restaurant = await TestData.CreateRestaurantAsync(_client);

        var details = await _client.GetFromJsonAsync<RestaurantResponse>($"/api/restaurants/{restaurant.Id}", TestData.Json);

        Assert.Equal(0, details!.AvailableDishCount);
    }

    [Fact]
    public async Task Returns_404_for_unknown_restaurant()
    {
        var response = await _client.GetAsync("/api/restaurants/999999");

        Assert.Equal(HttpStatusCode.NotFound, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }
}
