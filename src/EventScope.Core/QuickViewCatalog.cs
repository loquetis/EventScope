namespace EventScope.Core;

public sealed class QuickView
{
    public required string Id { get; init; }
    public required string Name { get; init; }
    public required string Description { get; init; }
    public TimeRangeKind TimeRange { get; init; }
    public IReadOnlyList<EventLevel> Levels { get; init; } = Array.Empty<EventLevel>();
    public IReadOnlyList<ChannelSpec> Channels { get; init; } = Array.Empty<ChannelSpec>();
    public string? Provider { get; init; }
    public string? Keyword { get; init; }
    public int MaxResults { get; init; } = 2000;

    public string EventIdDisplay
    {
        get
        {
            var parts = Channels.Select(channel =>
            {
                var ids = string.IsNullOrWhiteSpace(channel.EventIdText) ? "any ID" : channel.EventIdText.Trim();
                if (channel.DataMatches.Count == 0)
                    return $"{channel.LogName}: {ids}";
                var data = string.Join(", ", channel.DataMatches.Select(match => $"{match.FieldName}={match.Value}"));
                return $"{channel.LogName}: {ids} ({data})";
            });
            return string.Join("; ", parts);
        }
    }

    public SearchRequest ToSearchRequest(DateTimeOffset now) => new()
    {
        Logs = Channels.Select(channel => channel.LogName).ToList(),
        ChannelPlan = Channels,
        TimeRange = TimeRange,
        Levels = Levels,
        Provider = Provider,
        Keyword = Keyword,
        MaxResults = MaxResults,
        Now = now
    };
}

public static class QuickViewCatalog
{
    private static readonly EventLevel[] AllLevels =
    [
        EventLevel.Critical,
        EventLevel.Error,
        EventLevel.Warning,
        EventLevel.Information,
        EventLevel.Verbose
    ];

    private static readonly EventLevel[] ProblemLevels =
    [
        EventLevel.Critical,
        EventLevel.Error,
        EventLevel.Warning
    ];

    public static IReadOnlyList<QuickView> All { get; } =
    [
        Make(
            "unexpected-shutdown",
            "Unexpected shutdowns",
            "Unexpected shutdown, power loss, bugcheck, and planned restart (6008, 41, 1001, 1074) on the System log.",
            TimeRangeKind.Last30Days,
            AllLevels,
            Spec("System", "6008, 41, 1001, 1074")),
        Make(
            "failed-logons",
            "Failed logons",
            "Security event 4625 — an account failed to log on.",
            TimeRangeKind.Last7Days,
            AllLevels,
            Spec("Security", "4625")),
        Make(
            "account-lockouts",
            "Account lockouts",
            "Security event 4740 — a user account was locked out.",
            TimeRangeKind.Last7Days,
            AllLevels,
            Spec("Security", "4740")),
        Make(
            "service-failures",
            "Service failures",
            "System events 7000-7034 — a service failed to start or stopped unexpectedly.",
            TimeRangeKind.Last7Days,
            ProblemLevels,
            Spec("System", "7000-7034")),
        Make(
            "disk-ntfs",
            "Disk / NTFS",
            "System disk and NTFS errors (7, 11, 51, 55, 57, 98, 129, 153, 157).",
            TimeRangeKind.Last7Days,
            ProblemLevels,
            Spec("System", "7, 11, 51, 55, 57, 98, 129, 153, 157")),
        Make(
            "windows-update",
            "Windows Update",
            "Windows Update Client operational failures (20, 24, 25, 31, 34).",
            TimeRangeKind.Last30Days,
            ProblemLevels,
            Spec("Microsoft-Windows-WindowsUpdateClient/Operational", "20, 24, 25, 31, 34")),
        Make(
            "application-crashes",
            "Application crashes",
            "Application Error 1000 and Application Hang 1002.",
            TimeRangeKind.Last7Days,
            AllLevels,
            Spec("Application", "1000, 1002")),
        Make(
            "logon-history",
            "Logon / logoff",
            "Security logon 4624 and logoff 4634.",
            TimeRangeKind.Last24Hours,
            AllLevels,
            Spec("Security", "4624, 4634")),
        Make(
            "rdp-logons",
            "RDP logons",
            "Remote Desktop: Security 4624 logon type 10, session manager 21/22/25, and connection 1149.",
            TimeRangeKind.Last7Days,
            AllLevels,
            Spec("Security", "4624", new DataMatch("LogonType", "10")),
            Spec("Microsoft-Windows-TerminalServices-LocalSessionManager/Operational", "21, 22, 25"),
            Spec("Microsoft-Windows-TerminalServices-RemoteConnectionManager/Operational", "1149"))
    ];

    public static QuickView? Find(string id) =>
        All.FirstOrDefault(view => view.Id.Equals(id, StringComparison.OrdinalIgnoreCase));

    private static QuickView Make(
        string id,
        string name,
        string description,
        TimeRangeKind range,
        IReadOnlyList<EventLevel> levels,
        params ChannelSpec[] channels) => new()
    {
        Id = id,
        Name = name,
        Description = description,
        TimeRange = range,
        Levels = levels,
        Channels = channels
    };

    private static ChannelSpec Spec(string log, string eventIds, params DataMatch[] matches) => new()
    {
        LogName = log,
        EventIdText = eventIds,
        DataMatches = matches
    };
}
