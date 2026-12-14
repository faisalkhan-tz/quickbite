namespace QuickBite.Api.Common;

public static class ClockExtensions
{
    /// <summary>
    /// The current UTC time at the precision PostgreSQL stores (whole microseconds), so the value an API
    /// returns right after saving equals the value it returns when the row is read back later.
    /// </summary>
    public static DateTimeOffset GetUtcNowForStorage(this TimeProvider clock)
    {
        var now = clock.GetUtcNow();
        return now.AddTicks(-(now.Ticks % TimeSpan.TicksPerMicrosecond));
    }
}
