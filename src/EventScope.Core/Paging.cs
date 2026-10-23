namespace EventScope.Core;

public static class ResultPager
{
    public static PageWindow<T> Page<T>(IReadOnlyList<T> items, int pageIndex, int pageSize)
    {
        if (pageSize < 1)
            throw new ArgumentOutOfRangeException(nameof(pageSize), "Page size must be at least 1.");

        var total = items.Count;
        var pageCount = Math.Max(1, (int)Math.Ceiling(total / (double)pageSize));
        if (pageIndex < 0)
            pageIndex = 0;
        if (pageIndex >= pageCount)
            pageIndex = pageCount - 1;

        var slice = total == 0
            ? (IReadOnlyList<T>)Array.Empty<T>()
            : items.Skip(pageIndex * pageSize).Take(pageSize).ToList();

        return new PageWindow<T>(slice, pageIndex, pageCount, pageSize, total);
    }
}

public static class EventSorter
{
    public static IReadOnlyList<EventRecord> Sort(
        IEnumerable<EventRecord> events,
        EventSortColumn column,
        bool descending)
    {
        IEnumerable<EventRecord> ordered = column switch
        {
            EventSortColumn.Time => Order(events, e => e.TimeCreated, descending),
            EventSortColumn.Level => Order(events, e => (int)EventLevelFormatter.Normalize(e.Level), descending),
            EventSortColumn.EventId => Order(events, e => e.EventId, descending),
            EventSortColumn.Source => OrderText(events, e => e.Source, descending),
            EventSortColumn.Log => OrderText(events, e => e.LogName, descending),
            EventSortColumn.Computer => OrderText(events, e => e.Computer, descending),
            EventSortColumn.TaskCategory => OrderText(events, e => e.TaskCategory, descending),
            EventSortColumn.Message => OrderText(events, e => MessageText.FirstLine(e.Message), descending),
            _ => Order(events, e => e.TimeCreated, descending)
        };

        return ordered.ToList();
    }

    private static IEnumerable<EventRecord> Order<TKey>(
        IEnumerable<EventRecord> events,
        Func<EventRecord, TKey> key,
        bool descending)
        where TKey : IComparable<TKey> =>
        descending ? events.OrderByDescending(key) : events.OrderBy(key);

    private static IEnumerable<EventRecord> OrderText(
        IEnumerable<EventRecord> events,
        Func<EventRecord, string?> key,
        bool descending)
    {
        var comparison = StringComparer.OrdinalIgnoreCase;
        return descending
            ? events.OrderByDescending(e => key(e) ?? "", comparison)
            : events.OrderBy(e => key(e) ?? "", comparison);
    }
}
