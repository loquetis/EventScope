namespace EventScope.Core;

public static class MessageText
{
    public const int FirstLineLimit = 300;

    public static string FirstLine(string? message)
    {
        if (string.IsNullOrEmpty(message))
            return "";

        var cut = message.IndexOfAny(['\r', '\n']);
        var line = (cut < 0 ? message : message[..cut]).Trim();
        if (line.Length > FirstLineLimit)
            return line[..FirstLineLimit] + "…";
        return line;
    }
}

public static class EventLookup
{
    public static Uri BuildSearchUri(int eventId, string? source)
    {
        var query = string.IsNullOrWhiteSpace(source)
            ? $"Windows Event ID {eventId}"
            : $"Windows Event ID {eventId} {source.Trim()}";
        return new Uri("https://www.google.com/search?q=" + Uri.EscapeDataString(query));
    }
}
