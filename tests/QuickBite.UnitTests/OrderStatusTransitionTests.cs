using QuickBite.Api.Common;
using QuickBite.Api.Orders;

namespace QuickBite.UnitTests;

public sealed class OrderStatusTransitionTests
{
    private static readonly DateTimeOffset PlacedAt = new(2026, 12, 14, 12, 0, 0, TimeSpan.Zero);
    private static readonly DateTimeOffset Later = PlacedAt.AddMinutes(15);

    private static Order OrderIn(OrderStatus status) =>
        new() { Id = 42, Status = status, PlacedAt = PlacedAt, StatusChangedAt = PlacedAt };

    private static readonly (OrderStatus From, OrderStatus To)[] Allowed =
    [
        (OrderStatus.Placed, OrderStatus.Preparing),
        (OrderStatus.Preparing, OrderStatus.OutForDelivery),
        (OrderStatus.OutForDelivery, OrderStatus.Delivered),
    ];

    public static TheoryData<OrderStatus, OrderStatus> AllowedSteps()
    {
        var data = new TheoryData<OrderStatus, OrderStatus>();
        foreach (var (from, to) in Allowed) data.Add(from, to);
        return data;
    }

    /// <summary>Every other (from, to) pair of the 25: skips, backwards, same status, to Cancelled, from a final status.</summary>
    public static TheoryData<OrderStatus, OrderStatus> ForbiddenSteps()
    {
        var data = new TheoryData<OrderStatus, OrderStatus>();
        foreach (var from in Enum.GetValues<OrderStatus>())
        foreach (var to in Enum.GetValues<OrderStatus>())
            if (!Allowed.Contains((from, to)))
                data.Add(from, to);
        return data;
    }

    [Theory]
    [MemberData(nameof(AllowedSteps))]
    public void Moves_forward_one_step_and_records_the_time(OrderStatus from, OrderStatus to)
    {
        var order = OrderIn(from);

        order.AdvanceTo(to, Later);

        Assert.Equal(to, order.Status);
        Assert.Equal(Later, order.StatusChangedAt);
        Assert.Equal(PlacedAt, order.PlacedAt);
    }

    [Theory]
    [MemberData(nameof(ForbiddenSteps))]
    public void Any_other_change_is_a_conflict_and_changes_nothing(OrderStatus from, OrderStatus to)
    {
        var order = OrderIn(from);

        var error = Assert.Throws<ConflictException>(() => order.AdvanceTo(to, Later));

        Assert.Equal(from, order.Status);
        Assert.Equal(PlacedAt, order.StatusChangedAt);
        Assert.Contains(from.ToString(), error.Message);
    }

    [Theory]
    [InlineData(OrderStatus.Delivered)]
    [InlineData(OrderStatus.Cancelled)]
    public void Final_statuses_say_they_can_no_longer_change(OrderStatus final)
    {
        var error = Assert.Throws<ConflictException>(() => OrderIn(final).AdvanceTo(OrderStatus.Preparing, Later));

        Assert.Equal($"Order 42 is {final} and can no longer change.", error.Message);
    }

    [Fact]
    public void Skipping_a_step_names_both_statuses()
    {
        var error = Assert.Throws<ConflictException>(() => OrderIn(OrderStatus.Placed).AdvanceTo(OrderStatus.Delivered, Later));

        Assert.Equal("Cannot change order 42 from Placed to Delivered; orders move one step at a time.", error.Message);
    }

    [Fact]
    public void A_placed_order_can_be_cancelled_and_records_the_time()
    {
        var order = OrderIn(OrderStatus.Placed);

        order.Cancel("Ordered by mistake", Later);

        Assert.Equal(OrderStatus.Cancelled, order.Status);
        Assert.Equal(Later, order.StatusChangedAt);
        Assert.Equal(PlacedAt, order.PlacedAt);
        Assert.Equal("Ordered by mistake", order.CancellationReason);
        Assert.Equal(Later, order.CancelledAt);
    }

    [Theory]
    [InlineData(OrderStatus.Preparing)]
    [InlineData(OrderStatus.OutForDelivery)]
    [InlineData(OrderStatus.Delivered)]
    [InlineData(OrderStatus.Cancelled)]
    public void Cancelling_after_Placed_is_a_conflict_that_says_why_and_changes_nothing(OrderStatus status)
    {
        var order = OrderIn(status);

        var error = Assert.Throws<ConflictException>(() => order.Cancel("Too late", Later));

        Assert.Equal($"Order 42 is {status}; it can only be cancelled while Placed.", error.Message);
        Assert.Equal(status, order.Status);
        Assert.Equal(PlacedAt, order.StatusChangedAt);
        Assert.Null(order.CancellationReason);
        Assert.Null(order.CancelledAt);
    }
}
