using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.ModelBinding;
using QuickBite.Api.Common;

namespace QuickBite.Api.Orders;

[ApiController]
[Route("api/orders")]
public sealed class OrdersController(OrderService orders) : ControllerBase
{
    [HttpPost]
    [EndpointSummary("Place an order")]
    [EndpointDescription(
        "US-10. One customer orders 1 to 20 different dishes (quantity 1 to 10 each) from one open restaurant. " +
        "Each line keeps the dish's name and price at the time of ordering. Delivery costs ₹40 when the dishes " +
        "cost less than ₹500 and is free from ₹500 (both configurable). 400 for an invalid request; 404 for an " +
        "unknown customer or restaurant; 422 if the restaurant is closed, or a dish doesn't exist, belongs to " +
        "another restaurant or is unavailable (those dishes are listed in problemDishIds).")]
    [ProducesResponseType<OrderDetailsResponse>(StatusCodes.Status201Created)]
    public async Task<ActionResult<OrderDetailsResponse>> Place(PlaceOrderRequest request, CancellationToken ct)
    {
        var placed = await orders.PlaceAsync(request, ct);
        return CreatedAtAction(nameof(Get), new { id = placed.Id }, placed);
    }

    [HttpGet("{id:int}")]
    [EndpointSummary("View an order")]
    [EndpointDescription(
        "US-11 / US-16. Everything the customer ordered and was charged: the lines, subtotal, delivery fee and " +
        "total, the status and, for a cancelled order, the reason and time. 404 if the order doesn't exist.")]
    public Task<OrderDetailsResponse> Get(int id, CancellationToken ct) => orders.GetAsync(id, ct);

    [HttpPatch("{id:int}/status")]
    [EndpointSummary("Move an order forward")]
    [EndpointDescription(
        "US-13. Moves the order one step: Placed → Preparing → OutForDelivery → Delivered. 409 for skipping a " +
        "step, going backwards, changing a Delivered or Cancelled order, or when someone else changed the order " +
        "at the same moment. 404 if the order doesn't exist.")]
    public Task<OrderDetailsResponse> Advance(int id, AdvanceOrderRequest request, CancellationToken ct) =>
        orders.AdvanceAsync(id, request.Status!.Value, ct);

    // A Sprint 1 client posts no body and no Content-Type. Accepting an empty body turns that into the documented
    // 400 "reason is required" instead of a 415 from content negotiation.
    [HttpPost("{id:int}/cancel")]
    [EndpointSummary("Cancel an order")]
    [EndpointDescription(
        "US-14 / US-16. Cancels an order that is still Placed. A reason of 1 to 250 characters is required " +
        "(400 without one). 409 once the restaurant has started preparing it. 404 if the order doesn't exist.")]
    public async Task<ActionResult<OrderDetailsResponse>> Cancel(
        int id, [FromBody(EmptyBodyBehavior = EmptyBodyBehavior.Allow)] CancelOrderRequest? request, CancellationToken ct)
    {
        if (request is null)
        {
            ModelState.AddModelError(nameof(CancelOrderRequest.Reason), "The Reason field is required.");
            return ValidationProblem(ModelState);
        }

        return await orders.CancelAsync(id, request.Reason, ct);
    }

    [HttpGet("/api/customers/{customerId:int}/orders")]
    [EndpointSummary("Order history")]
    [EndpointDescription(
        "US-12. A customer's orders, newest first, optionally filtered by status, one page at a time. Each entry " +
        "shows the restaurant, number of dishes, total, status and when it was placed. 404 if the customer " +
        "doesn't exist.")]
    public Task<PagedResult<OrderSummaryResponse>> History(
        int customerId, [FromQuery] OrderHistoryQuery query, CancellationToken ct) =>
        orders.ListForCustomerAsync(customerId, query, ct);
}
