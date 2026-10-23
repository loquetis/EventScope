namespace EventScope.Core;

public static class SearchRequestCompiler
{
    public static EventQuery Compile(SearchRequest request)
    {
        var (start, end) = TimeRangeResolver.Resolve(
            request.TimeRange,
            request.Now,
            request.CustomStart,
            request.CustomEnd);

        IReadOnlyList<ChannelQuery> channels;
        if (request.ChannelPlan is { Count: > 0 })
        {
            channels = request.ChannelPlan.Select(spec => new ChannelQuery
            {
                LogName = spec.LogName.Trim(),
                EventIds = EventIdFilter.Parse(spec.EventIdText),
                DataMatches = spec.DataMatches
            }).ToList();
        }
        else
        {
            var ids = EventIdFilter.Parse(request.SharedEventIdText);
            channels = request.Logs
                .Where(log => !string.IsNullOrWhiteSpace(log))
                .Select(log => log.Trim())
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .Select(log => new ChannelQuery { LogName = log, EventIds = ids })
                .ToList();
        }

        return new EventQuery
        {
            Channels = channels,
            StartUtc = start,
            EndUtc = end,
            Levels = request.Levels,
            ProviderContains = string.IsNullOrWhiteSpace(request.Provider) ? null : request.Provider.Trim(),
            Keyword = string.IsNullOrWhiteSpace(request.Keyword) ? null : request.Keyword.Trim(),
            MaxResults = request.MaxResults
        };
    }
}
