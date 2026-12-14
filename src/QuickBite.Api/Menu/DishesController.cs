using Microsoft.AspNetCore.Mvc;
using QuickBite.Api.Common;

namespace QuickBite.Api.Menu;

[ApiController]
[Route("api/restaurants/{restaurantId:int}/dishes")]
public sealed class DishesController(DishService dishes) : ControllerBase
{
    /// <summary>US-05: add a dish to the restaurant's menu.</summary>
    [HttpPost]
    [ProducesResponseType<DishResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<DishResponse>> Add(int restaurantId, DishRequest request, CancellationToken ct)
    {
        var created = await dishes.AddAsync(restaurantId, request, ct);
        return CreatedAtAction(nameof(Get), new { restaurantId, dishId = created.Id }, created);
    }

    /// <summary>US-08: browse the restaurant's menu, optionally filtered, sorted and paged.</summary>
    [HttpGet]
    public Task<PagedResult<DishResponse>> List(int restaurantId, [FromQuery] MenuQuery query, CancellationToken ct) =>
        dishes.ListAsync(restaurantId, query, ct);

    /// <summary>US-06: edit a dish. The same rules as adding one apply.</summary>
    [HttpPut("{dishId:int}")]
    public Task<DishResponse> Update(int restaurantId, int dishId, DishRequest request, CancellationToken ct) =>
        dishes.UpdateAsync(restaurantId, dishId, request, ct);

    /// <summary>US-07: mark a dish available or unavailable.</summary>
    [HttpPatch("{dishId:int}/availability")]
    public Task<DishResponse> SetAvailability(
        int restaurantId, int dishId, SetDishAvailabilityRequest request, CancellationToken ct) =>
        dishes.SetAvailabilityAsync(restaurantId, dishId, request.IsAvailable!.Value, ct);

    [HttpGet("{dishId:int}")]
    public Task<DishResponse> Get(int restaurantId, int dishId, CancellationToken ct) =>
        dishes.GetAsync(restaurantId, dishId, ct);
}
