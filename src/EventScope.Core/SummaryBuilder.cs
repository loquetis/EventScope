using System.Globalization;

namespace EventScope.Core;

public static class SummaryBuilder
{
    private static readonly EventLevel[] LevelOrder =
    [
        EventLevel.Critical,
        EventLevel.Error,
        EventLevel.Warning,
        EventLevel.Information,
        EventLevel.Verbose
    ];

    public static SummaryReport Build(IReadOnlyList<EventRecord> events)
    {
        var byLevel = LevelOrder.Select(level => new SummaryBucket(
            EventLevelFormatter.DisplayName(level),
            events.Count(record => EventLevelFormatter.Normalize(record.Level) == level),
            null)).ToList();

        var byEventId = events
            .GroupBy(record => record.EventId)
            .Select(group => new SummaryBucket(
                group.Key.ToString(CultureInfo.InvariantCulture),
                group.Count(),
                group.Select(record => MessageText.FirstLine(record.Message)).FirstOrDefault(line => line.Length > 0)))
            .OrderByDescending(bucket => bucket.Count)
            .ThenBy(bucket => int.Parse(bucket.Key, CultureInfo.InvariantCulture))
            .ToList();

        var bySource = events
            .GroupBy(record => string.IsNullOrWhiteSpace(record.Source) ? "(unknown)" : record.Source, StringComparer.OrdinalIgnoreCase)
            .Select(group =>
            {
                var name = group.First().Source;
                if (string.IsNullOrWhiteSpace(name))
                    name = "(unknown)";
                return new SummaryBucket(name, group.Count(), null);
            })
            .OrderByDescending(bucket => bucket.Count)
            .ThenBy(bucket => bucket.Key, StringComparer.OrdinalIgnoreCase)
            .ToList();

        var topErrors = events
            .Where(record => record.Level is EventLevel.Critical or EventLevel.Error)
            .GroupBy(record => (record.EventId, Source: record.Source ?? ""))
            .Select(group => new SummaryBucket(
                string.Create(CultureInfo.InvariantCulture, $"{group.Key.EventId} · {group.Key.Source}"),
                group.Count(),
                group.Select(record => MessageText.FirstLine(record.Message)).FirstOrDefault(line => line.Length > 0)))
            .OrderByDescending(bucket => bucket.Count)
            .ThenBy(bucket => bucket.Key, StringComparer.OrdinalIgnoreCase)
            .Take(10)
            .ToList();

        return new SummaryReport(events.Count, byLevel, byEventId, bySource, topErrors);
    }
}
