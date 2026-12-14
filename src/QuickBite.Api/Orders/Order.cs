using QuickBite.Api.Common;
using QuickBite.Api.Customers;
using QuickBite.Api.Restaurants;

namespace QuickBite.Api.Orders;

/// <summary>
/// A financial record: what the customer was charged never changes after the order is placed, and orders are
/// never deleted (their customer and restaurant cannot be deleted while orders reference them).
/// </summary>
public sealed class Order
{
    public int Id { get; set; }
    public int CustomerId { get; set; }
    public Customer Customer { get; set; } = null!;
    public int RestaurantId { get; set; }
    public Restaurant Restaurant { get; set; } = null!;
    public OrderStatus Status { get; set; }
    public decimal Subtotal { get; set; }
    public decimal DeliveryFee { get; set; }
    public decimal Total { get; set; }
    public DateTimeOffset PlacedAt { get; set; }
    public DateTimeOffset StatusChangedAt { get; set; }

    /// <summary>US-16 (Sprint 2). Null for orders that are not cancelled, and for orders cancelled before Sprint 2.</summary>
    public string? CancellationReason { get; set; }

    /// <summary>US-16 (Sprint 2). Null for orders that are not cancelled, and for orders cancelled before Sprint 2.</summary>
    public DateTimeOffset? CancelledAt { get; set; }

    /// <summary>PostgreSQL's xmin row version: concurrent updates to the same order fail instead of overwriting.</summary>
    public uint Version { get; set; }

    public List<OrderItem> Items { get; set; } = [];

    /// <summary>The single step forward the restaurant may take from each status (US-13).</summary>
    private static readonly IReadOnlyDictionary<OrderStatus, OrderStatus> NextStep = new Dictionary<OrderStatus, OrderStatus>
    {
        [OrderStatus.Placed] = OrderStatus.Preparing,
        [OrderStatus.Preparing] = OrderStatus.OutForDelivery,
        [OrderStatus.OutForDelivery] = OrderStatus.Delivered,
    };

    public bool IsFinal => Status is OrderStatus.Delivered or OrderStatus.Cancelled;

    /// <summary>
    /// US-13: move the order one step along Placed → Preparing → OutForDelivery → Delivered.
    /// Skipping a step, going backwards or changing a Delivered/Cancelled order is a conflict.
    /// </summary>
    public void AdvanceTo(OrderStatus next, DateTimeOffset now)
    {
        if (IsFinal)
            throw new ConflictException($"Order {Id} is {Status} and can no longer change.");

        if (!NextStep.TryGetValue(Status, out var allowed) || allowed != next)
            throw new ConflictException(
                $"Cannot change order {Id} from {Status} to {next}; orders move one step at a time.");

        Status = next;
        StatusChangedAt = now;
    }

    /// <summary>
    /// US-14 / US-16: the customer may cancel only before the restaurant starts preparing the order, and says why.
    /// </summary>
    public void Cancel(string reason, DateTimeOffset now)
    {
        if (Status != OrderStatus.Placed)
            throw new ConflictException($"Order {Id} is {Status}; it can only be cancelled while Placed.");

        Status = OrderStatus.Cancelled;
        StatusChangedAt = now;
        CancellationReason = reason;
        CancelledAt = now;
    }
}
