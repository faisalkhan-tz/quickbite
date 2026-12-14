using System.Net;
using System.Net.Http.Json;
using QuickBite.Api.Common;
using QuickBite.Api.Customers;
using QuickBite.Api.Menu;
using QuickBite.Api.Restaurants;

namespace QuickBite.IntegrationTests;

/// <summary>A fresh database comes with sample data, so the API can be explored straight after a clone.</summary>
[Collection("api")]
public sealed class SeedDataTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Sample_restaurants_span_three_cities_with_two_open()
    {
        var restaurants = new List<RestaurantResponse>();
        for (var id = 1; id <= 4; id++)
            restaurants.Add((await _client.GetFromJsonAsync<RestaurantResponse>($"/api/restaurants/{id}", TestData.Json))!);

        Assert.Equal(["Pune", "Mumbai", "Bengaluru"], restaurants.Select(r => r.City).Distinct());
        Assert.Equal(2, restaurants.Count(r => r.IsOpen));
        Assert.Equal("Spice Hub", restaurants[0].Name);
        Assert.Equal(new DateTimeOffset(2026, 11, 2, 9, 0, 0, TimeSpan.Zero), restaurants[0].JoinedAt);
    }

    [Fact]
    public async Task Every_sample_menu_covers_all_categories_and_one_dish_is_off_sale()
    {
        var dishes = new List<DishResponse>();
        for (var id = 1; id <= 4; id++)
        {
            var page = await _client.GetFromJsonAsync<PagedResult<DishResponse>>(
                $"/api/restaurants/{id}/dishes?pageSize=100", TestData.Json);
            Assert.Equal(Enum.GetValues<DishCategory>().Order(), page!.Items.Select(d => d.Category).Distinct().Order());
            dishes.AddRange(page.Items);
        }

        Assert.Single(dishes, d => !d.IsAvailable);
    }

    [Fact]
    public async Task Sample_customers_are_seeded_and_their_emails_are_taken()
    {
        var asha = await _client.GetFromJsonAsync<CustomerResponse>("/api/customers/1", TestData.Json);
        Assert.Equal("Asha Rao", asha!.FullName);
        Assert.Equal(HttpStatusCode.OK, (await _client.GetAsync("/api/customers/3")).StatusCode);

        var duplicate = await _client.PostAsJsonAsync("/api/customers",
            new { fullName = "Someone Else", email = "ASHA.RAO@example.com", phone = "9000000000" });

        Assert.Equal(HttpStatusCode.Conflict, duplicate.StatusCode);
    }

    [Fact]
    public async Task New_rows_are_numbered_after_the_sample_data()
    {
        var restaurant = await TestData.CreateRestaurantAsync(_client);
        var dish = await TestData.CreateDishAsync(_client, restaurant.Id);
        var customer = await TestData.CreateCustomerAsync(_client);

        Assert.True(restaurant.Id >= 1000, $"restaurant id {restaurant.Id}");
        Assert.True(dish.Id >= 1000, $"dish id {dish.Id}");
        Assert.True(customer.Id >= 1000, $"customer id {customer.Id}");
    }
}
