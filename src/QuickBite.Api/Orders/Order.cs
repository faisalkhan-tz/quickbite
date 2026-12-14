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

    /// <summary>PostgreSQL's xmin row version: concurrent updates to the same order fail instead of overwriting.</summary>
    public uint Version { get; set; }

    public List<OrderItem> Items { get; set; } = [];
}
