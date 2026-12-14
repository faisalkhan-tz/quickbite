using Microsoft.AspNetCore.Mvc;

namespace QuickBite.Api.Orders;

[ApiController]
[Route("api/orders")]
public sealed class OrdersController(OrderService orders) : ControllerBase
{
    /// <summary>US-10: place an order with one restaurant.</summary>
    [HttpPost]
    [ProducesResponseType<OrderDetailsResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<OrderDetailsResponse>> Place(PlaceOrderRequest request, CancellationToken ct)
    {
        var placed = await orders.PlaceAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = placed.Id }, placed);
    }

    [HttpGet("{id:int}")]
    public Task<OrderDetailsResponse> Get(int id, CancellationToken ct) => orders.GetAsync(id, ct);
}
