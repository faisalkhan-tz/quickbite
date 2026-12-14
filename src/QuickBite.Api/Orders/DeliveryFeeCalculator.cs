using Microsoft.Extensions.Options;

namespace QuickBite.Api.Orders;

/// <summary>US-10 AC8: ₹40 when the dishes cost less than ₹500, free from ₹500 upwards (both configurable).</summary>
public sealed class DeliveryFeeCalculator(IOptions<DeliveryOptions> options)
{
    public decimal FeeFor(decimal subtotal)
    {
        var fee = subtotal < options.Value.FreeFromSubtotal ? options.Value.Fee : 0m;

        // Money is accurate to 2 decimal places. Adding 0.00m also gives the value a scale of 2, so a configured
        // "40" is reported as 40.00 straight away, just as it reads back from the numeric(10,2) column.
        return decimal.Round(fee, 2, MidpointRounding.AwayFromZero) + 0.00m;
    }
}
