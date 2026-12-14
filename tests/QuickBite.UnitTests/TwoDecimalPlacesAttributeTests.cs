using QuickBite.Api.Common;

namespace QuickBite.UnitTests;

public sealed class TwoDecimalPlacesAttributeTests
{
    private readonly TwoDecimalPlacesAttribute _attribute = new();

    [Theory]
    [InlineData("100")]
    [InlineData("99.9")]
    [InlineData("99.99")]
    [InlineData("99.990")]
    [InlineData("0.01")]
    public void Accepts_at_most_two_decimal_places(string value) =>
        Assert.True(_attribute.IsValid(decimal.Parse(value)));

    [Theory]
    [InlineData("99.999")]
    [InlineData("0.001")]
    [InlineData("10.0001")]
    public void Rejects_more_than_two_decimal_places(string value) =>
        Assert.False(_attribute.IsValid(decimal.Parse(value)));

    [Fact]
    public void Null_is_left_to_Required() => Assert.True(_attribute.IsValid(null));
}
