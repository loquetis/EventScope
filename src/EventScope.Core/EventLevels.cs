namespace EventScope.Core;

public static class EventLevelFormatter
{
    public static string DisplayName(EventLevel level) => level switch
    {
        EventLevel.Critical => "Critical",
        EventLevel.Error => "Error",
        EventLevel.Warning => "Warning",
        EventLevel.Verbose => "Verbose",
        _ => "Information"
    };

    public static EventLevel Normalize(EventLevel level) =>
        level == EventLevel.LogAlways ? EventLevel.Information : level;

    /// <summary>
    /// Security audit events are stored as level 0. Selecting Information includes both 0 and 4
    /// so those events are not dropped by a level filter.
    /// </summary>
    public static IReadOnlyList<int> ExpandCodes(IEnumerable<EventLevel> levels)
    {
        var set = new SortedSet<int>();
        foreach (var level in levels)
        {
            if (level is EventLevel.Information or EventLevel.LogAlways)
            {
                set.Add((int)EventLevel.LogAlways);
                set.Add((int)EventLevel.Information);
                continue;
            }

            set.Add((int)level);
        }

        return set.ToArray();
    }

    public static bool Matches(EventLevel actual, IReadOnlyList<EventLevel> selected)
    {
        if (selected.Count == 0)
            return true;

        var codes = ExpandCodes(selected);
        return codes.Contains((int)actual);
    }
}
