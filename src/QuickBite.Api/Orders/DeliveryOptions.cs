namespace QuickBite.Api.Orders;

/// <summary>Delivery fee settings, bound from the "Delivery" configuration section so they change without code.</summary>
public sealed class DeliveryOptions
{
    public const string SectionName = "Delivery";

    /// <summary>The fee in INR charged when the dishes cost less than <see cref="FreeFromSubtotal"/>.</summary>
    public decimal Fee { get; set; } = 40m;

    /// <summary>The dishes subtotal in INR from which delivery is free.</summary>
    public decimal FreeFromSubtotal { get; set; } = 500m;
}
