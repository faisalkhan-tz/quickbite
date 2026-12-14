namespace QuickBite.Api.Orders;

/// <summary>Placed → Preparing → OutForDelivery → Delivered; Placed → Cancelled. Delivered and Cancelled are final.</summary>
public enum OrderStatus
{
    Placed,
    Preparing,
    OutForDelivery,
    Delivered,
    Cancelled,
}
