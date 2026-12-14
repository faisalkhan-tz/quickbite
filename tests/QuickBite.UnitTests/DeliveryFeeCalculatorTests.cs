using Microsoft.Extensions.Options;
using QuickBite.Api.Orders;

namespace QuickBite.UnitTests;

public sealed class DeliveryFeeCalculatorTests
{
    private static DeliveryFeeCalculator Calculator(decimal fee = 40m, decimal freeFrom = 500m) =>
        new(Options.Create(new DeliveryOptions { Fee = fee, FreeFromSubtotal = freeFrom }));

    // The spec's worked examples (section 6, "Delivery fee examples").
    [Theory]
    [InlineData("320.00", "40.00")]
    [InlineData("499.99", "40.00")]
    [InlineData("500.00", "0.00")]
    [InlineData("1250.50", "0.00")]
    public void Charges_40_below_500_and_nothing_from_500(string subtotal, string expectedFee) =>
        Assert.Equal(decimal.Parse(expectedFee), Calculator().FeeFor(decimal.Parse(subtotal)));

    [Theory]
    [InlineData("299.99", "25")]
    [InlineData("300", "0")]
    public void Uses_configured_values(string subtotal, string expectedFee) =>
        Assert.Equal(decimal.Parse(expectedFee), Calculator(fee: 25m, freeFrom: 300m).FeeFor(decimal.Parse(subtotal)));

    [Theory]
    [InlineData("100", "40.00")]
    [InlineData("600", "0.00")]
    public void Fee_is_expressed_with_two_decimal_places(string subtotal, string expected) =>
        Assert.Equal(expected, Calculator().FeeFor(decimal.Parse(subtotal)).ToString(System.Globalization.CultureInfo.InvariantCulture));

    [Fact]
    public void Defaults_match_the_spec()
    {
        var defaults = new DeliveryOptions();

        Assert.Equal(40m, defaults.Fee);
        Assert.Equal(500m, defaults.FreeFromSubtotal);
    }
}
