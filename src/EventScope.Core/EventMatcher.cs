namespace EventScope.Core;

public static class EventMatcher
{
    public static bool Matches(EventRecord record, EventQuery query)
    {
        if (!EventLevelFormatter.Matches(record.Level, query.Levels))
            return false;

        var time = record.TimeCreated.ToUniversalTime();
        if (query.StartUtc is not null && time < query.StartUtc.Value.ToUniversalTime())
            return false;
        if (query.EndUtc is not null && time > query.EndUtc.Value.ToUniversalTime())
            return false;

        if (!string.IsNullOrWhiteSpace(query.ProviderContains) &&
            (record.Source ?? "").IndexOf(query.ProviderContains.Trim(), StringComparison.OrdinalIgnoreCase) < 0)
            return false;

        if (!string.IsNullOrWhiteSpace(query.Keyword) && !ContainsKeyword(record, query.Keyword.Trim()))
            return false;

        foreach (var channel in query.Channels)
        {
            if (!record.LogName.Equals(channel.LogName, StringComparison.OrdinalIgnoreCase))
                continue;
            if (!channel.EventIds.Matches(record.EventId))
                continue;
            if (!DataMatches(record, channel.DataMatches))
                continue;
            return true;
        }

        return false;
    }

    private static bool DataMatches(EventRecord record, IReadOnlyList<DataMatch> matches)
    {
        foreach (var match in matches)
        {
            var found = false;
            foreach (var pair in record.Data)
            {
                if (!pair.Key.Equals(match.FieldName, StringComparison.OrdinalIgnoreCase))
                    continue;
                if (!string.Equals(pair.Value, match.Value, StringComparison.OrdinalIgnoreCase))
                    return false;
                found = true;
                break;
            }

            if (!found)
                return false;
        }

        return true;
    }

    private static bool ContainsKeyword(EventRecord record, string keyword)
    {
        if ((record.Message ?? "").IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
            return true;
        if ((record.Xml ?? "").IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
            return true;
        foreach (var pair in record.Data)
        {
            if ((pair.Value ?? "").IndexOf(keyword, StringComparison.OrdinalIgnoreCase) >= 0)
                return true;
        }

        return false;
    }
}

public static class EventSearch
{
    public static IReadOnlyList<EventRecord> Execute(IEnumerable<EventRecord> source, EventQuery query)
    {
        QueryValidator.Validate(query);
        return source
            .Where(record => EventMatcher.Matches(record, query))
            .OrderByDescending(record => record.TimeCreated)
            .ThenByDescending(record => record.RecordId ?? 0)
            .Take(query.MaxResults)
            .ToList();
    }
}
