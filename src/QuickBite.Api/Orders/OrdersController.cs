using Microsoft.AspNetCore.Mvc;
using QuickBite.Api.Common;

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

    /// <summary>US-11: the full details of one order.</summary>
    [HttpGet("{id:int}")]
    public Task<OrderDetailsResponse> Get(int id, CancellationToken ct) => orders.GetAsync(id, ct);

    /// <summary>US-13: move an order to its next status (restaurant manager).</summary>
    [HttpPatch("{id:int}/status")]
    public Task<OrderDetailsResponse> Advance(int id, AdvanceOrderRequest request, CancellationToken ct) =>
        orders.AdvanceAsync(id, request.Status!.Value, ct);

    /// <summary>US-14 / US-16: the customer cancels an order while it is still Placed, giving a reason.</summary>
    [HttpPost("{id:int}/cancel")]
    public Task<OrderDetailsResponse> Cancel(int id, CancelOrderRequest request, CancellationToken ct) =>
        orders.CancelAsync(id, request.Reason, ct);

    /// <summary>US-12: a customer's order history, newest first.</summary>
    [HttpGet("/api/customers/{customerId:int}/orders")]
    public Task<PagedResult<OrderSummaryResponse>> History(
        int customerId, [FromQuery] OrderHistoryQuery query, CancellationToken ct) =>
        orders.ListForCustomerAsync(customerId, query, ct);
}
