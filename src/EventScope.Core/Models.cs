namespace EventScope.Core;

public enum EventLevel
{
    LogAlways = 0,
    Critical = 1,
    Error = 2,
    Warning = 3,
    Information = 4,
    Verbose = 5
}

public enum TimeRangeKind
{
    LastHour,
    Last24Hours,
    Last7Days,
    Last30Days,
    Custom,
    AnyTime
}

public enum AccessProblem
{
    Other,
    NeedsAdministrator,
    RemoteBlocked
}

public enum EventSortColumn
{
    Time,
    Level,
    EventId,
    Source,
    Log,
    Computer,
    TaskCategory,
    Message
}

public sealed class EventRecord
{
    public static IReadOnlyDictionary<string, string> EmptyData { get; } =
        new Dictionary<string, string>();

    public required DateTimeOffset TimeCreated { get; init; }
    public EventLevel Level { get; init; } = EventLevel.Information;
    public required int EventId { get; init; }
    public string Source { get; init; } = "";
    public string LogName { get; init; } = "";
    public string Computer { get; init; } = "";
    public string TaskCategory { get; init; } = "";
    public string Message { get; init; } = "";
    public string Xml { get; init; } = "";
    public long? RecordId { get; init; }
    public IReadOnlyDictionary<string, string> Data { get; init; } = EmptyData;
}

public readonly record struct EventIdRange(int Start, int End)
{
    public bool Contains(int id) => id >= Start && id <= End;
}

public readonly record struct DataMatch(string FieldName, string Value);

public sealed class ChannelQuery
{
    public required string LogName { get; init; }
    public EventIdFilter EventIds { get; init; } = EventIdFilter.Any;
    public IReadOnlyList<DataMatch> DataMatches { get; init; } = Array.Empty<DataMatch>();
}

public sealed class EventQuery
{
    public required IReadOnlyList<ChannelQuery> Channels { get; init; }
    public DateTimeOffset? StartUtc { get; set; }
    public DateTimeOffset? EndUtc { get; set; }
    public IReadOnlyList<EventLevel> Levels { get; set; } = Array.Empty<EventLevel>();
    public string? ProviderContains { get; set; }
    public string? Keyword { get; set; }
    public int MaxResults { get; set; } = 2000;
}

public sealed class ChannelSpec
{
    public required string LogName { get; init; }
    public string EventIdText { get; init; } = "";
    public IReadOnlyList<DataMatch> DataMatches { get; init; } = Array.Empty<DataMatch>();
}

public sealed class SearchRequest
{
    public IReadOnlyList<string> Logs { get; init; } = Array.Empty<string>();
    public string? SharedEventIdText { get; init; }
    public IReadOnlyList<ChannelSpec>? ChannelPlan { get; init; }
    public TimeRangeKind TimeRange { get; init; } = TimeRangeKind.Last24Hours;
    public DateTimeOffset? CustomStart { get; init; }
    public DateTimeOffset? CustomEnd { get; init; }
    public IReadOnlyList<EventLevel> Levels { get; init; } = Array.Empty<EventLevel>();
    public string? Provider { get; init; }
    public string? Keyword { get; init; }
    public int MaxResults { get; init; } = 2000;
    public DateTimeOffset Now { get; init; } = DateTimeOffset.UtcNow;
}

public sealed class SessionRequest
{
    public string? Computer { get; init; }
    public string? Domain { get; init; }
    public string? User { get; init; }
    public string? Password { get; init; }

    public bool HasAlternateCredentials => !string.IsNullOrWhiteSpace(User);
}

public sealed record ReadProgress(int EventsRead, string? CurrentLog, string Message);

public sealed record ChannelError(string LogName, string Message, AccessProblem Problem);

public sealed class EventReadResult
{
    public required IReadOnlyList<EventRecord> Events { get; init; }
    public IReadOnlyList<ChannelError> Errors { get; init; } = Array.Empty<ChannelError>();
    public bool Cancelled { get; init; }
}

public sealed record SummaryBucket(string Key, int Count, string? Sample);

public sealed record SummaryReport(
    int Total,
    IReadOnlyList<SummaryBucket> ByLevel,
    IReadOnlyList<SummaryBucket> ByEventId,
    IReadOnlyList<SummaryBucket> BySource,
    IReadOnlyList<SummaryBucket> TopErrors);

public readonly record struct PageWindow<T>(
    IReadOnlyList<T> Items,
    int PageIndex,
    int PageCount,
    int PageSize,
    int TotalCount);

public sealed class LaunchOptions
{
    public LaunchOptions(bool demo) => Demo = demo;

    public bool Demo { get; }

    public static LaunchOptions Parse(IEnumerable<string>? args)
    {
        var demo = false;
        if (args is not null)
        {
            foreach (var arg in args)
            {
                if (string.Equals(arg, "--demo", StringComparison.OrdinalIgnoreCase))
                    demo = true;
            }
        }

        return new LaunchOptions(demo);
    }
}

public sealed class FilterPreset
{
    public string Name { get; set; } = "Preset";
    public int Version { get; set; } = 1;
    public string? Computer { get; set; }
    public string TimeRange { get; set; } = nameof(TimeRangeKind.Last24Hours);
    public DateTimeOffset? CustomStart { get; set; }
    public DateTimeOffset? CustomEnd { get; set; }
    public List<string> Levels { get; set; } = new();
    public List<string> Logs { get; set; } = new();
    public string? EventIds { get; set; }
    public List<PresetChannel>? Channels { get; set; }
    public string? Provider { get; set; }
    public string? Keyword { get; set; }
    public int MaxResults { get; set; } = 2000;
    public int PageSize { get; set; } = 100;
}

public sealed class PresetChannel
{
    public string LogName { get; set; } = "";
    public string? EventIds { get; set; }
    public List<PresetDataMatch>? DataMatches { get; set; }
}

public sealed class PresetDataMatch
{
    public string FieldName { get; set; } = "";
    public string Value { get; set; } = "";
}
