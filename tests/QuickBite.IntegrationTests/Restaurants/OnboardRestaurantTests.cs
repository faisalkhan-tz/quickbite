using System.Net;
using System.Net.Http.Json;
using QuickBite.Api.Restaurants;

namespace QuickBite.IntegrationTests.Restaurants;

[Collection("api")]
public sealed class OnboardRestaurantTests(ApiFactory factory)
{
    private readonly HttpClient _client = factory.CreateClient();

    [Fact]
    public async Task Creates_closed_restaurant_with_join_time()
    {
        var response = await _client.PostAsJsonAsync("/api/restaurants", new { name = "Spice Hub", city = "Pune" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var body = (await response.Content.ReadFromJsonAsync<RestaurantResponse>(TestData.Json))!;
        Assert.True(body.Id > 0);
        Assert.Equal("Spice Hub", body.Name);
        Assert.Equal("Pune", body.City);
        Assert.False(body.IsOpen);
        Assert.InRange(body.JoinedAt, DateTimeOffset.UtcNow.AddMinutes(-1), DateTimeOffset.UtcNow.AddMinutes(1));
        Assert.EndsWith($"/api/restaurants/{body.Id}", response.Headers.Location?.ToString());
    }

    [Fact]
    public async Task Created_restaurant_can_be_fetched_from_its_location()
    {
        var created = await _client.PostAsJsonAsync("/api/restaurants", new { name = "Tandoor Tales", city = "Delhi" });

        var body = (await created.Content.ReadFromJsonAsync<RestaurantResponse>(TestData.Json))!;

        var fetched = await _client.GetFromJsonAsync<RestaurantResponse>(created.Headers.Location, TestData.Json);

        Assert.Equal(body, fetched); // including JoinedAt: the response must report exactly what was stored
        Assert.Equal("Tandoor Tales", fetched!.Name);
        Assert.False(fetched.IsOpen);
    }

    public static TheoryData<object> InvalidRequests => new()
    {
        new { name = "", city = "Pune" },
        new { name = "   ", city = "Pune" },
        new { city = "Pune" },
        new { name = "Spice Hub", city = (string?)null },
        new { name = "Spice Hub" },
        new { name = new string('a', 101), city = "Pune" },
        new { name = "Spice Hub", city = new string('c', 101) },
    };

    [Theory]
    [MemberData(nameof(InvalidRequests))]
    public async Task Rejects_invalid_request_with_400(object request)
    {
        var response = await _client.PostAsJsonAsync("/api/restaurants", request);

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Equal("application/problem+json", response.Content.Headers.ContentType?.MediaType);
    }

    [Fact]
    public async Task Accepts_name_of_exactly_100_chars()
    {
        var response = await _client.PostAsJsonAsync("/api/restaurants", new { name = new string('a', 100), city = "Pune" });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
    }
}
