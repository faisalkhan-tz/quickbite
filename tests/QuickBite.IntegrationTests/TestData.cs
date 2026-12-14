using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;
using QuickBite.Api.Customers;
using QuickBite.Api.Menu;
using QuickBite.Api.Orders;
using QuickBite.Api.Restaurants;

namespace QuickBite.IntegrationTests;

/// <summary>Helpers that create the rows a test needs through the public API.</summary>
public static class TestData
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter() },
    };

    /// <summary>A city no other test uses, so list assertions are not disturbed by other data.</summary>
    public static string UniqueCity() => "City-" + Guid.NewGuid().ToString("N")[..12];

    public static async Task<RestaurantResponse> CreateRestaurantAsync(
        HttpClient client, string? city = null, string? name = null, bool open = false)
    {
        var response = await client.PostAsJsonAsync("/api/restaurants",
            new CreateRestaurantRequest(name ?? "Restaurant " + Guid.NewGuid().ToString("N")[..6], city ?? UniqueCity()), Json);
        response.EnsureSuccessStatusCode();
        var restaurant = (await response.Content.ReadFromJsonAsync<RestaurantResponse>(Json))!;
        return open ? await SetRestaurantOpenAsync(client, restaurant.Id, true) : restaurant;
    }

    public static async Task<CustomerResponse> CreateCustomerAsync(HttpClient client, string fullName = "Test Customer")
    {
        var response = await client.PostAsJsonAsync("/api/customers",
            new SignUpRequest(fullName, $"customer.{Guid.NewGuid():N}@example.com", "9876543210"), Json);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<CustomerResponse>(Json))!;
    }

    public static async Task<OrderDetailsResponse> PlaceOrderAsync(
        HttpClient client, int customerId, int restaurantId, params (int dishId, int quantity)[] lines)
    {
        var response = await client.PostAsJsonAsync("/api/orders", new
        {
            customerId,
            restaurantId,
            items = lines.Select(l => new { l.dishId, l.quantity }).ToArray(),
        }, Json);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<OrderDetailsResponse>(Json))!;
    }

    public static async Task<RestaurantResponse> SetRestaurantOpenAsync(HttpClient client, int restaurantId, bool isOpen)
    {
        var response = await client.PatchAsJsonAsync($"/api/restaurants/{restaurantId}/status", new { isOpen }, Json);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<RestaurantResponse>(Json))!;
    }

    public static async Task<DishResponse> SetDishAvailabilityAsync(HttpClient client, int restaurantId, int dishId, bool isAvailable)
    {
        var response = await client.PatchAsJsonAsync(
            $"/api/restaurants/{restaurantId}/dishes/{dishId}/availability", new { isAvailable }, Json);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<DishResponse>(Json))!;
    }

    public static async Task<DishResponse> CreateDishAsync(
        HttpClient client, int restaurantId, decimal price = 100m, string? name = null,
        DishCategory category = DishCategory.MainCourse)
    {
        var response = await client.PostAsJsonAsync($"/api/restaurants/{restaurantId}/dishes",
            new DishRequest(name ?? "Dish " + Guid.NewGuid().ToString("N")[..6], null, price, category), Json);
        response.EnsureSuccessStatusCode();
        return (await response.Content.ReadFromJsonAsync<DishResponse>(Json))!;
    }
}
