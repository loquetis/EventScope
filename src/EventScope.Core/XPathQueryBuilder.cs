using System.Globalization;
using System.Text;

namespace EventScope.Core;

public static class XPathLiteral
{
    public static string Quote(string value)
    {
        if (value.Length == 0)
            return "''";
        if (!value.Contains('\''))
            return "'" + value + "'";
        if (!value.Contains('"'))
            return "\"" + value + "\"";

        var parts = new List<string>();
        var text = new StringBuilder();
        void Flush()
        {
            if (text.Length == 0)
                return;
            parts.Add("'" + text + "'");
            text.Clear();
        }

        foreach (var ch in value)
        {
            if (ch == '\'')
            {
                Flush();
                parts.Add("\"'\"");
            }
            else
            {
                text.Append(ch);
            }
        }

        Flush();
        return "concat(" + string.Join(", ", parts) + ")";
    }
}

public static class XPathQueryBuilder
{
    public static string Build(EventQuery query, ChannelQuery channel)
    {
        var system = new List<string>();
        var level = LevelPredicate(query.Levels);
        if (level is not null)
            system.Add(level);

        var time = TimePredicate(query.StartUtc, query.EndUtc);
        if (time is not null)
            system.Add(time);

        if (!string.IsNullOrWhiteSpace(query.ProviderContains))
            system.Add($"contains(Provider/@Name, {XPathLiteral.Quote(query.ProviderContains.Trim())})");

        var ids = EventIdPredicate(channel.EventIds);
        if (ids is not null)
            system.Add(ids);

        var clauses = new List<string>();
        if (system.Count > 0)
            clauses.Add("System[" + string.Join(" and ", system) + "]");

        foreach (var match in channel.DataMatches)
        {
            clauses.Add(
                "EventData[Data[@Name=" + XPathLiteral.Quote(match.FieldName) + "]=" + XPathLiteral.Quote(match.Value) + "]");
        }

        if (!string.IsNullOrWhiteSpace(query.Keyword))
            clauses.Add("contains(., " + XPathLiteral.Quote(query.Keyword.Trim()) + ")");

        if (clauses.Count == 0)
            return "*";

        return "*[" + string.Join(" and ", clauses) + "]";
    }

    public static string FormatSystemTime(DateTimeOffset value) =>
        value.ToUniversalTime().ToString("yyyy-MM-ddTHH:mm:ss.fffffffZ", CultureInfo.InvariantCulture);

    private static string? LevelPredicate(IReadOnlyList<EventLevel> levels)
    {
        var codes = EventLevelFormatter.ExpandCodes(levels);
        if (codes.Count == 0)
            return null;
        if (codes.Count == 1)
            return "Level=" + codes[0].ToString(CultureInfo.InvariantCulture);
        return "(" + string.Join(" or ", codes.Select(c => "Level=" + c.ToString(CultureInfo.InvariantCulture))) + ")";
    }

    private static string? TimePredicate(DateTimeOffset? start, DateTimeOffset? end)
    {
        if (start is null && end is null)
            return null;

        var parts = new List<string>(2);
        if (start is not null)
            parts.Add("@SystemTime>=" + XPathLiteral.Quote(FormatSystemTime(start.Value)));
        if (end is not null)
            parts.Add("@SystemTime<=" + XPathLiteral.Quote(FormatSystemTime(end.Value)));
        return "TimeCreated[" + string.Join(" and ", parts) + "]";
    }

    private static string? EventIdPredicate(EventIdFilter filter)
    {
        if (filter.IsUnrestricted)
            return null;

        var parts = new List<string>(2);
        if (filter.Include.Count > 0)
            parts.Add(JoinOr(filter.Include));
        if (filter.Exclude.Count > 0)
            parts.Add("not(" + JoinOr(filter.Exclude) + ")");
        return string.Join(" and ", parts);
    }

    private static string JoinOr(IReadOnlyList<EventIdRange> ranges)
    {
        var bits = ranges.Select(FormatRange).ToArray();
        if (bits.Length == 1)
            return bits[0];
        return "(" + string.Join(" or ", bits) + ")";
    }

    private static string FormatRange(EventIdRange range)
    {
        if (range.Start == range.End)
            return "EventID=" + range.Start.ToString(CultureInfo.InvariantCulture);
        return string.Create(
            CultureInfo.InvariantCulture,
            $"(EventID>={range.Start} and EventID<={range.End})");
    }
}
