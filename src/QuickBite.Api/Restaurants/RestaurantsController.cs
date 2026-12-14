using Microsoft.AspNetCore.Mvc;
using QuickBite.Api.Common;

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

    /// <summary>US-02: browse restaurants, optionally by city and open state, sorted and paged.</summary>
    [HttpGet]
    public Task<PagedResult<RestaurantSummary>> List([FromQuery] RestaurantListQuery query, CancellationToken ct) =>
        restaurants.ListAsync(query, ct);

    /// <summary>US-04: open or close the restaurant.</summary>
    [HttpPatch("{id:int}/status")]
    public Task<RestaurantResponse> SetStatus(int id, SetRestaurantStatusRequest request, CancellationToken ct) =>
        restaurants.SetOpenAsync(id, request.IsOpen!.Value, ct);

    [HttpGet("{id:int}")]
    public Task<RestaurantResponse> Get(int id, CancellationToken ct) => restaurants.GetAsync(id, ct);
}
