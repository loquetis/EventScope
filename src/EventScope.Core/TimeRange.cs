namespace EventScope.Core;

public static class TimeRangeResolver
{
    public static (DateTimeOffset? Start, DateTimeOffset? End) Resolve(
        TimeRangeKind kind,
        DateTimeOffset now,
        DateTimeOffset? customStart,
        DateTimeOffset? customEnd)
    {
        return kind switch
        {
            TimeRangeKind.LastHour => (now.AddHours(-1), now),
            TimeRangeKind.Last24Hours => (now.AddHours(-24), now),
            TimeRangeKind.Last7Days => (now.AddDays(-7), now),
            TimeRangeKind.Last30Days => (now.AddDays(-30), now),
            TimeRangeKind.Custom => (customStart, customEnd),
            TimeRangeKind.AnyTime => (null, null),
            _ => throw new ArgumentOutOfRangeException(nameof(kind), kind, "Unknown time range.")
        };
    }
}
