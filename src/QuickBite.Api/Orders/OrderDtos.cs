using System.ComponentModel.DataAnnotations;
using QuickBite.Api.Common;

namespace QuickBite.Api.Orders;

// The two order request types are classes, not positional records, so their validation attributes sit on
// properties: MVC and a plain System.ComponentModel.DataAnnotations.Validator then check exactly the same rules.
// The properties have init setters because OpenAPI marks [Required] properties as required in the JSON
// metadata, and System.Text.Json rejects a required property it cannot set.

public sealed class OrderLineRequest(int dishId, int quantity)
{
    [Range(1, int.MaxValue)]
    public int DishId { get; init; } = dishId;

    [Range(1, 10)]
    public int Quantity { get; init; } = quantity;
}

/// <summary>US-10: one customer orders 1 to 20 different dishes from one restaurant.</summary>
public sealed class PlaceOrderRequest(int customerId, int restaurantId, List<OrderLineRequest> items) : IValidatableObject
{
    [Range(1, int.MaxValue)]
    public int CustomerId { get; init; } = customerId;

    [Range(1, int.MaxValue)]
    public int RestaurantId { get; init; } = restaurantId;

    [Required, MinLength(1), MaxLength(20)]
    public List<OrderLineRequest> Items { get; init; } = items;

    public IEnumerable<ValidationResult> Validate(ValidationContext validationContext)
    {
        // JSON like "items": [null] binds a null line; MVC does not validate collection elements for null.
        var lines = Items ?? [];
        for (var i = 0; i < lines.Count; i++)
        {
            if (lines[i] is null)
                yield return new ValidationResult(
                    $"Every item must be a dish and a quantity; item {i + 1} is empty.", [nameof(Items)]);
        }

        var repeated = lines.OfType<OrderLineRequest>()
            .GroupBy(line => line.DishId).Where(g => g.Count() > 1).Select(g => g.Key);
        foreach (var dishId in repeated)
        {
            yield return new ValidationResult(
                $"Dish {dishId} appears more than once; increase its quantity instead.", [nameof(Items)]);
        }
    }
}

/// <summary>US-13: the status to move the order to (the next step only).</summary>
public sealed record AdvanceOrderRequest([Required] OrderStatus? Status);

/// <summary>US-16 (Sprint 2): cancelling an order requires a non-blank reason of at most 250 characters.</summary>
public sealed record CancelOrderRequest([Required(AllowEmptyStrings = false), MaxLength(250)] string Reason);

/// <summary>US-12 query string: optional status filter plus paging.</summary>
public sealed class OrderHistoryQuery : PagingQuery
{
    public OrderStatus? Status { get; init; }
}

/// <summary>US-12: one entry in a customer's order history (no dish list).</summary>
public sealed record OrderSummaryResponse(
    int Id, string RestaurantName, int DishCount, decimal Total, OrderStatus Status, DateTimeOffset PlacedAt);

public sealed record OrderLineResponse(int DishId, string DishName, decimal UnitPrice, int Quantity, decimal LineTotal);

/// <summary>
/// US-10 / US-11: everything the customer ordered and was charged. US-16: the cancellation reason and time,
/// null unless the order was cancelled (and null for orders cancelled before Sprint 2).
/// </summary>
public sealed record OrderDetailsResponse(
    int Id,
    OrderStatus Status,
    int RestaurantId,
    string RestaurantName,
    int CustomerId,
    string CustomerName,
    DateTimeOffset PlacedAt,
    DateTimeOffset StatusChangedAt,
    IReadOnlyList<OrderLineResponse> Items,
    decimal Subtotal,
    decimal DeliveryFee,
    decimal Total,
    string? CancellationReason,
    DateTimeOffset? CancelledAt);
