using Microsoft.AspNetCore.Mvc;

namespace QuickBite.Api.Restaurants;

[ApiController]
[Route("api/restaurants")]
public sealed class RestaurantsController(RestaurantService restaurants) : ControllerBase
{
    /// <summary>US-01: onboard a restaurant. It starts closed.</summary>
    [HttpPost]
    [ProducesResponseType<RestaurantResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<RestaurantResponse>> Create(CreateRestaurantRequest request, CancellationToken ct)
    {
        var created = await restaurants.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpGet("{id:int}")]
    public Task<RestaurantResponse> Get(int id, CancellationToken ct) => restaurants.GetAsync(id, ct);
}
