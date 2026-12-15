using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using QuickBite.Api.Common;

namespace QuickBite.Api.Menu;

[ApiController]
[Route("api/restaurants/{restaurantId:int}/dishes")]
public sealed class DishesController(DishService dishes) : ControllerBase
{
    [HttpPost]
    [EndpointSummary("Add a dish")]
    [EndpointDescription(
        "US-05 / US-15. Adds a dish to the restaurant's menu: a name up to 100 characters, an optional " +
        "description up to 500, a price above ₹0 and at most ₹10,000 with at most two decimals, a category " +
        "(Starter, MainCourse, Dessert or Beverage) and an optional isVegetarian flag (false if left out). New " +
        "dishes are available. 404 if the restaurant doesn't exist.")]
    [ProducesResponseType<DishResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<DishResponse>> Add(int restaurantId, DishRequest request, CancellationToken ct)
    {
        var created = await dishes.AddAsync(restaurantId, request, ct);
        return CreatedAtAction(nameof(Get), new { restaurantId, dishId = created.Id }, created);
    }

    [HttpGet]
    [EndpointSummary("Browse a menu")]
    [EndpointDescription(
        "US-08 / US-15. The restaurant's dishes, optionally filtered by category, maximum price, availableOnly " +
        "and vegetarianOnly, sorted by name or price, one page at a time. 404 if the restaurant doesn't exist.")]
    public Task<PagedResult<DishResponse>> List(int restaurantId, [FromQuery] MenuQuery query, CancellationToken ct) =>
        dishes.ListAsync(restaurantId, query, ct);

    [HttpPut("{dishId:int}")]
    [EndpointSummary("Edit a dish")]
    [EndpointDescription(
        "US-06. Replaces the dish's name, description, price and category, under the same rules as adding one. " +
        "Leaving out isVegetarian keeps its current value. Orders already placed keep the name and price they " +
        "were charged. 404 if the dish isn't on this restaurant's menu.")]
    public Task<DishResponse> Update(int restaurantId, int dishId, DishRequest request, CancellationToken ct) =>
        dishes.UpdateAsync(restaurantId, dishId, request, ct);

    [HttpPatch("{dishId:int}/availability")]
    [EndpointSummary("Take a dish off sale or put it back")]
    [EndpointDescription(
        "US-07. Sets isAvailable. An unavailable dish stays on the menu but can't be ordered. " +
        "404 if the dish isn't on this restaurant's menu.")]
    public Task<DishResponse> SetAvailability(
        int restaurantId, int dishId, SetDishAvailabilityRequest request, CancellationToken ct) =>
        dishes.SetAvailabilityAsync(restaurantId, dishId, request.IsAvailable!.Value, ct);

    [HttpGet("{dishId:int}")]
    [EndpointSummary("View a dish")]
    [EndpointDescription("One dish on the restaurant's menu. 404 if the dish isn't on this restaurant's menu.")]
    public Task<DishResponse> Get(int restaurantId, int dishId, CancellationToken ct) =>
        dishes.GetAsync(restaurantId, dishId, ct);
}
