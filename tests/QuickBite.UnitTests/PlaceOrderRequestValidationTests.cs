using System.ComponentModel.DataAnnotations;
using QuickBite.Api.Orders;

namespace QuickBite.UnitTests;

/// <summary>
/// Validates a request the way MVC does: the request's own attributes and IValidatableObject rules,
/// plus the attributes on every line.
/// </summary>
public sealed class PlaceOrderRequestValidationTests
{
    private static List<ValidationResult> Validate(PlaceOrderRequest request)
    {
        var results = new List<ValidationResult>();
        Validator.TryValidateObject(request, new ValidationContext(request), results, validateAllProperties: true);
        foreach (var line in (request.Items ?? []).OfType<OrderLineRequest>())
            Validator.TryValidateObject(line, new ValidationContext(line), results, validateAllProperties: true);
        return results;
    }

    private static PlaceOrderRequest Request(params OrderLineRequest[] lines) => new(customerId: 1, restaurantId: 1, [.. lines]);

    private static OrderLineRequest[] DistinctLines(int count) =>
        Enumerable.Range(1, count).Select(id => new OrderLineRequest(id, 1)).ToArray();

    [Fact]
    public void A_normal_order_is_valid() =>
        Assert.Empty(Validate(Request(new OrderLineRequest(1, 2), new OrderLineRequest(2, 1))));

    [Fact]
    public void No_dishes_is_invalid() => Assert.NotEmpty(Validate(Request()));

    [Fact]
    public void Missing_items_list_is_invalid() => Assert.NotEmpty(Validate(new PlaceOrderRequest(1, 1, null!)));

    [Fact]
    public void A_null_line_is_invalid_and_does_not_throw() =>
        Assert.Contains(Validate(Request(null!, new OrderLineRequest(1, 1))),
            r => r.ErrorMessage == "Every item must be a dish and a quantity; item 1 is empty.");

    [Fact]
    public void Twenty_different_dishes_is_valid() => Assert.Empty(Validate(Request(DistinctLines(20))));

    [Fact]
    public void Twenty_one_different_dishes_is_invalid() => Assert.NotEmpty(Validate(Request(DistinctLines(21))));

    [Theory]
    [InlineData(0)]
    [InlineData(11)]
    [InlineData(-1)]
    public void Quantity_outside_1_to_10_is_invalid(int quantity) =>
        Assert.NotEmpty(Validate(Request(new OrderLineRequest(1, quantity))));

    [Theory]
    [InlineData(1)]
    [InlineData(10)]
    public void Quantity_at_the_limits_is_valid(int quantity) =>
        Assert.Empty(Validate(Request(new OrderLineRequest(1, quantity))));

    [Fact]
    public void The_same_dish_twice_is_invalid_and_named()
    {
        var results = Validate(Request(new OrderLineRequest(7, 1), new OrderLineRequest(8, 1), new OrderLineRequest(7, 2)));

        var error = Assert.Single(results);
        Assert.Contains(nameof(PlaceOrderRequest.Items), error.MemberNames);
        Assert.Contains("7", error.ErrorMessage);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(1, 0)]
    public void Customer_and_restaurant_ids_are_required(int customerId, int restaurantId) =>
        Assert.NotEmpty(Validate(new PlaceOrderRequest(customerId, restaurantId, [new OrderLineRequest(1, 1)])));
}
