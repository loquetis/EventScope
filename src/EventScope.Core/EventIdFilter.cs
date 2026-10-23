using System.Globalization;

namespace EventScope.Core;

public sealed class EventIdParseException : FormatException
{
    public EventIdParseException(string message) : base(message)
    {
    }
}

public sealed class EventIdFilter
{
    private EventIdFilter(IReadOnlyList<EventIdRange> include, IReadOnlyList<EventIdRange> exclude)
    {
        Include = include;
        Exclude = exclude;
    }

    public static EventIdFilter Any { get; } = new(Array.Empty<EventIdRange>(), Array.Empty<EventIdRange>());

    public IReadOnlyList<EventIdRange> Include { get; }
    public IReadOnlyList<EventIdRange> Exclude { get; }
    public bool IsUnrestricted => Include.Count == 0 && Exclude.Count == 0;

    public bool Matches(int eventId)
    {
        foreach (var range in Exclude)
        {
            if (range.Contains(eventId))
                return false;
        }

        if (Include.Count == 0)
            return true;

        foreach (var range in Include)
        {
            if (range.Contains(eventId))
                return true;
        }

        return false;
    }

    public static EventIdFilter Parse(string? text)
    {
        if (string.IsNullOrWhiteSpace(text))
            return Any;

        var include = new List<EventIdRange>();
        var exclude = new List<EventIdRange>();
        var tokens = text.Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);
        if (tokens.Length == 0)
            return Any;

        foreach (var token in tokens)
        {
            var (range, isExclude) = ParseToken(token);
            if (isExclude)
                exclude.Add(range);
            else
                include.Add(range);
        }

        return new EventIdFilter(include, exclude);
    }

    public static (EventIdRange Range, bool Exclude) ParseToken(string token)
    {
        if (string.IsNullOrWhiteSpace(token))
            throw new EventIdParseException("The event ID list contains an empty entry.");

        var body = token.Trim();
        var exclude = false;
        if (body[0] == '-')
        {
            exclude = true;
            body = body[1..].Trim();
        }

        if (body.Length == 0)
            throw new EventIdParseException(
                $"Could not parse event ID \"{token.Trim()}\". Use IDs, ranges such as 7000-7034, and exclusions such as -4624.");

        var dash = body.IndexOf('-');
        if (dash < 0)
        {
            var id = ParseId(body, token);
            return (new EventIdRange(id, id), exclude);
        }

        if (body.IndexOf('-', dash + 1) >= 0)
            throw new EventIdParseException(
                $"Could not parse event ID \"{token.Trim()}\". A range has one hyphen, for example 7000-7034.");

        var left = body[..dash].Trim();
        var right = body[(dash + 1)..].Trim();
        if (left.Length == 0 || right.Length == 0)
            throw new EventIdParseException(
                $"Could not parse event ID \"{token.Trim()}\". A range needs a start and an end, for example 7000-7034.");

        var start = ParseId(left, token);
        var end = ParseId(right, token);
        if (start > end)
            throw new EventIdParseException($"Event ID range \"{token.Trim()}\" is reversed. Put the lower ID first.");

        return (new EventIdRange(start, end), exclude);
    }

    public string ToDisplayString()
    {
        var parts = new List<string>(Include.Count + Exclude.Count);
        foreach (var range in Include)
            parts.Add(Format(range, false));
        foreach (var range in Exclude)
            parts.Add(Format(range, true));
        return string.Join(", ", parts);
    }

    private static string Format(EventIdRange range, bool exclude)
    {
        var body = range.Start == range.End
            ? range.Start.ToString(CultureInfo.InvariantCulture)
            : string.Create(CultureInfo.InvariantCulture, $"{range.Start}-{range.End}");
        return exclude ? "-" + body : body;
    }

    private static int ParseId(string number, string token)
    {
        if (!int.TryParse(number, NumberStyles.None, CultureInfo.InvariantCulture, out var id) || id is < 0 or > 65535)
            throw new EventIdParseException(
                $"\"{token.Trim()}\" is not a valid event ID. IDs are whole numbers from 0 through 65535.");
        return id;
    }
}
