using QuickBite.Api.Common;

namespace QuickBite.UnitTests;

public sealed class ClockExtensionsTests
{
    private sealed class FixedClock(DateTimeOffset now) : TimeProvider
    {
        public override DateTimeOffset GetUtcNow() => now;
    }

    [Fact]
    public void Drops_sub_microsecond_ticks_to_match_postgres_timestamptz()
    {
        var now = new DateTimeOffset(2026, 12, 14, 10, 30, 0, TimeSpan.Zero).AddTicks(1_234_567); // 0.1234567 s

        var stored = new FixedClock(now).GetUtcNowForStorage();

        Assert.Equal(now.AddTicks(-7), stored); // 0.123456 s: whole microseconds only
        Assert.Equal(TimeSpan.Zero, stored.Offset);
    }

    [Fact]
    public void Whole_microseconds_are_unchanged()
    {
        var now = new DateTimeOffset(2026, 12, 14, 10, 30, 0, TimeSpan.Zero).AddTicks(1_234_560);

        Assert.Equal(now, new FixedClock(now).GetUtcNowForStorage());
    }
}
