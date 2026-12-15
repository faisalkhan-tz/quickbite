using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using QuickBite.Api.Common;

namespace QuickBite.Api.Restaurants;

[ApiController]
[Route("api/restaurants")]
public sealed class RestaurantsController(RestaurantService restaurants) : ControllerBase
{
    [HttpPost]
    [EndpointSummary("Onboard a restaurant")]
    [EndpointDescription(
        "US-01. Creates a restaurant with a name and a city, each up to 100 characters. New restaurants start " +
        "closed. 400 if a field is missing, blank or too long.")]
    [ProducesResponseType<RestaurantResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<RestaurantResponse>> Create(CreateRestaurantRequest request, CancellationToken ct)
    {
        var created = await restaurants.CreateAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = created.Id }, created);
    }

    [HttpGet]
    [EndpointSummary("Browse restaurants")]
    [EndpointDescription(
        "US-02. Lists restaurants, optionally filtered by city (exact name, any letter case) and by open or " +
        "closed, sorted by name or joinedAt, one page at a time (pageSize 1–100, default 20). 400 for an " +
        "unsupported sort field or paging outside its limits.")]
    public Task<PagedResult<RestaurantSummary>> List([FromQuery] RestaurantListQuery query, CancellationToken ct) =>
        restaurants.ListAsync(query, ct);

    [HttpPatch("{id:int}/status")]
    [EndpointSummary("Open or close a restaurant")]
    [EndpointDescription(
        "US-04. Sets isOpen. A closed restaurant still appears when browsing and its existing orders keep moving, " +
        "but it takes no new orders. 404 if the restaurant doesn't exist.")]
    public Task<RestaurantResponse> SetStatus(int id, SetRestaurantStatusRequest request, CancellationToken ct) =>
        restaurants.SetOpenAsync(id, request.IsOpen!.Value, ct);

    [HttpGet("{id:int}")]
    [EndpointSummary("View a restaurant")]
    [EndpointDescription(
        "US-03. A restaurant's details, including how many of its dishes are currently available. " +
        "404 if the restaurant doesn't exist.")]
    public Task<RestaurantResponse> Get(int id, CancellationToken ct) => restaurants.GetAsync(id, ct);
}
