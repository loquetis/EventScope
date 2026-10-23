using System.Globalization;
using System.Xml.Linq;

namespace EventScope.Core;

public sealed class EventXmlException : Exception
{
    public EventXmlException(string message) : base(message)
    {
    }

    public EventXmlException(string message, Exception inner) : base(message, inner)
    {
    }
}

public static class EventXml
{
    private static readonly XNamespace Ns = "http://schemas.microsoft.com/win/2004/08/events/event";

    public static string Create(
        string log,
        string source,
        int eventId,
        EventLevel level,
        DateTimeOffset time,
        string computer,
        long recordId,
        string task,
        IReadOnlyDictionary<string, string> data,
        string message)
    {
        var system = new XElement(Ns + "System",
            new XElement(Ns + "Provider", new XAttribute("Name", source ?? "")),
            new XElement(Ns + "EventID", eventId.ToString(CultureInfo.InvariantCulture)),
            new XElement(Ns + "Level", ((int)level).ToString(CultureInfo.InvariantCulture)),
            new XElement(Ns + "TimeCreated",
                new XAttribute("SystemTime", XPathQueryBuilder.FormatSystemTime(time))),
            new XElement(Ns + "EventRecordID", recordId.ToString(CultureInfo.InvariantCulture)),
            new XElement(Ns + "Channel", log ?? ""),
            new XElement(Ns + "Computer", computer ?? ""));

        var eventData = new XElement(Ns + "EventData");
        foreach (var pair in data)
            eventData.Add(new XElement(Ns + "Data", new XAttribute("Name", pair.Key), pair.Value ?? ""));

        var rendering = new XElement(Ns + "RenderingInfo",
            new XAttribute("Culture", "en-US"),
            new XElement(Ns + "Message", message ?? ""),
            new XElement(Ns + "Level", EventLevelFormatter.DisplayName(level)),
            new XElement(Ns + "Task", task ?? ""));

        var document = new XDocument(new XElement(Ns + "Event", system, eventData, rendering));
        return document.ToString(SaveOptions.DisableFormatting);
    }

    public static EventRecord Parse(string xml)
    {
        if (string.IsNullOrWhiteSpace(xml))
            throw new EventXmlException("Event XML is empty.");

        XDocument document;
        try
        {
            document = XDocument.Parse(xml);
        }
        catch (System.Xml.XmlException ex)
        {
            throw new EventXmlException("Event XML is not valid XML.", ex);
        }

        var root = document.Root ?? throw new EventXmlException("Event XML has no root element.");
        var ns = root.Name.Namespace;
        var system = root.Element(ns + "System") ?? throw new EventXmlException("Event XML is missing the System element.");

        var eventIdText = system.Element(ns + "EventID")?.Value?.Trim();
        if (!int.TryParse(eventIdText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var eventId))
            throw new EventXmlException("Event XML is missing a numeric EventID.");

        var level = EventLevel.Information;
        var levelText = system.Element(ns + "Level")?.Value?.Trim();
        if (int.TryParse(levelText, NumberStyles.Integer, CultureInfo.InvariantCulture, out var levelCode) &&
            Enum.IsDefined(typeof(EventLevel), levelCode))
            level = (EventLevel)levelCode;

        var timeText = system.Element(ns + "TimeCreated")?.Attribute("SystemTime")?.Value;
        if (!DateTimeOffset.TryParse(
                timeText,
                CultureInfo.InvariantCulture,
                DateTimeStyles.AssumeUniversal | DateTimeStyles.AdjustToUniversal,
                out var time))
            throw new EventXmlException("Event XML is missing TimeCreated.");

        var data = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        var eventData = root.Element(ns + "EventData");
        if (eventData is not null)
        {
            foreach (var node in eventData.Elements(ns + "Data"))
            {
                var name = node.Attribute("Name")?.Value;
                if (string.IsNullOrWhiteSpace(name))
                    continue;
                data[name] = node.Value ?? "";
            }
        }

        var rendering = root.Element(ns + "RenderingInfo");
        long? recordId = null;
        if (long.TryParse(system.Element(ns + "EventRecordID")?.Value, NumberStyles.Integer, CultureInfo.InvariantCulture, out var rid))
            recordId = rid;

        return new EventRecord
        {
            TimeCreated = time,
            Level = level,
            EventId = eventId,
            Source = system.Element(ns + "Provider")?.Attribute("Name")?.Value ?? "",
            LogName = system.Element(ns + "Channel")?.Value ?? "",
            Computer = system.Element(ns + "Computer")?.Value ?? "",
            TaskCategory = rendering?.Element(ns + "Task")?.Value ?? "",
            Message = rendering?.Element(ns + "Message")?.Value ?? "",
            Xml = xml,
            RecordId = recordId,
            Data = data
        };
    }

    public static string FormatPretty(string? xml)
    {
        if (string.IsNullOrWhiteSpace(xml))
            return "";
        try
        {
            return XDocument.Parse(xml).ToString();
        }
        catch (System.Xml.XmlException)
        {
            return xml;
        }
    }
}
