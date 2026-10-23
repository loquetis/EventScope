using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace EventScope.Core;

public static class CsvExporter
{
    public static readonly string[] Headers =
    [
        "TimeCreated",
        "Level",
        "EventId",
        "Source",
        "Log",
        "Computer",
        "TaskCategory",
        "RecordId",
        "Message"
    ];

    public static string Export(IEnumerable<EventRecord> events)
    {
        var builder = new StringBuilder();
        builder.Append(string.Join(",", Headers));
        builder.Append("\r\n");
        foreach (var record in events)
        {
            builder.Append(Field(record.TimeCreated.ToUniversalTime().ToString("o", CultureInfo.InvariantCulture), false));
            builder.Append(',');
            builder.Append(Field(EventLevelFormatter.DisplayName(record.Level), true));
            builder.Append(',');
            builder.Append(record.EventId.ToString(CultureInfo.InvariantCulture));
            builder.Append(',');
            builder.Append(Field(record.Source, true));
            builder.Append(',');
            builder.Append(Field(record.LogName, true));
            builder.Append(',');
            builder.Append(Field(record.Computer, true));
            builder.Append(',');
            builder.Append(Field(record.TaskCategory, true));
            builder.Append(',');
            builder.Append(record.RecordId?.ToString(CultureInfo.InvariantCulture) ?? "");
            builder.Append(',');
            builder.Append(Field(record.Message, true));
            builder.Append("\r\n");
        }

        return builder.ToString();
    }

    internal static string Field(string? value, bool guardFormula)
    {
        var text = value ?? "";
        if (guardFormula && text.Length > 0 && text[0] is '=' or '+' or '-' or '@' or '\t')
            text = "'" + text;

        var quote = text.Contains('"') || text.Contains(',') || text.Contains('\n') || text.Contains('\r');
        if (text.Contains('"'))
            text = text.Replace("\"", "\"\"", StringComparison.Ordinal);
        return quote ? "\"" + text + "\"" : text;
    }
}

public static class JsonExporter
{
    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static string Export(IEnumerable<EventRecord> events)
    {
        var rows = events.Select(record => new ExportRow
        {
            TimeCreated = record.TimeCreated,
            Level = EventLevelFormatter.DisplayName(record.Level),
            LevelCode = (int)record.Level,
            EventId = record.EventId,
            Source = record.Source,
            Log = record.LogName,
            Computer = record.Computer,
            TaskCategory = record.TaskCategory,
            RecordId = record.RecordId,
            Message = record.Message,
            Data = record.Data.Count == 0 ? null : new Dictionary<string, string>(record.Data)
        });
        return JsonSerializer.Serialize(rows, Options);
    }

    private sealed class ExportRow
    {
        public DateTimeOffset TimeCreated { get; set; }
        public string Level { get; set; } = "";
        public int LevelCode { get; set; }
        public int EventId { get; set; }
        public string Source { get; set; } = "";
        public string Log { get; set; } = "";
        public string Computer { get; set; } = "";
        public string TaskCategory { get; set; } = "";
        public long? RecordId { get; set; }
        public string Message { get; set; } = "";
        public Dictionary<string, string>? Data { get; set; }
    }
}

public sealed class PresetFormatException : Exception
{
    public PresetFormatException(string message) : base(message)
    {
    }

    public PresetFormatException(string message, Exception inner) : base(message, inner)
    {
    }
}

public static class PresetSerializer
{
    public const int SupportedVersion = 1;

    private static readonly JsonSerializerOptions Options = new()
    {
        WriteIndented = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        PropertyNameCaseInsensitive = true,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull
    };

    public static string Serialize(FilterPreset preset)
    {
        if (string.IsNullOrWhiteSpace(preset.Name))
            throw new PresetFormatException("A preset needs a name.");
        preset.Version = SupportedVersion;
        return JsonSerializer.Serialize(preset, Options);
    }

    public static FilterPreset Deserialize(string json)
    {
        if (string.IsNullOrWhiteSpace(json))
            throw new PresetFormatException("The preset file is empty.");

        FilterPreset? preset;
        try
        {
            preset = JsonSerializer.Deserialize<FilterPreset>(json, Options);
        }
        catch (JsonException ex)
        {
            throw new PresetFormatException("The preset file is not valid JSON.", ex);
        }

        if (preset is null)
            throw new PresetFormatException("The preset file is not valid JSON.");
        if (preset.Version != SupportedVersion)
            throw new PresetFormatException($"This preset uses version {preset.Version}. EventScope reads version {SupportedVersion}.");
        if (string.IsNullOrWhiteSpace(preset.Name))
            preset.Name = "Preset";
        if (!Enum.TryParse<TimeRangeKind>(preset.TimeRange, ignoreCase: true, out _))
            throw new PresetFormatException($"The preset time range \"{preset.TimeRange}\" is not recognized.");

        preset.Logs ??= new List<string>();
        preset.Levels ??= new List<string>();
        return preset;
    }

    public static FilterPreset FromSearch(string name, SearchRequest request, string? computer, int pageSize, string? eventIdDisplay)
    {
        List<PresetChannel>? channels = null;
        if (request.ChannelPlan is { Count: > 0 })
        {
            channels = request.ChannelPlan.Select(spec => new PresetChannel
            {
                LogName = spec.LogName,
                EventIds = spec.EventIdText,
                DataMatches = spec.DataMatches.Count == 0
                    ? null
                    : spec.DataMatches.Select(match => new PresetDataMatch
                    {
                        FieldName = match.FieldName,
                        Value = match.Value
                    }).ToList()
            }).ToList();
        }

        return new FilterPreset
        {
            Name = name,
            Version = SupportedVersion,
            Computer = string.IsNullOrWhiteSpace(computer) ? null : computer.Trim(),
            TimeRange = request.TimeRange.ToString(),
            CustomStart = request.CustomStart,
            CustomEnd = request.CustomEnd,
            Levels = request.Levels.Select(level => level.ToString()).Distinct().ToList(),
            Logs = request.Logs.ToList(),
            EventIds = eventIdDisplay,
            Channels = channels,
            Provider = request.Provider,
            Keyword = request.Keyword,
            MaxResults = request.MaxResults,
            PageSize = pageSize
        };
    }

    public static SearchRequest ToSearch(FilterPreset preset, DateTimeOffset now)
    {
        if (!Enum.TryParse<TimeRangeKind>(preset.TimeRange, ignoreCase: true, out var range))
            throw new PresetFormatException($"The preset time range \"{preset.TimeRange}\" is not recognized.");

        var levels = new List<EventLevel>();
        foreach (var name in preset.Levels ?? [])
        {
            if (!Enum.TryParse<EventLevel>(name, ignoreCase: true, out var level))
                throw new PresetFormatException($"The preset level \"{name}\" is not recognized.");
            levels.Add(level);
        }

        IReadOnlyList<ChannelSpec>? plan = null;
        if (preset.Channels is { Count: > 0 })
        {
            plan = preset.Channels.Select(channel => new ChannelSpec
            {
                LogName = channel.LogName,
                EventIdText = channel.EventIds ?? "",
                DataMatches = channel.DataMatches is null
                    ? Array.Empty<DataMatch>()
                    : channel.DataMatches.Select(match => new DataMatch(match.FieldName, match.Value)).ToList()
            }).ToList();
        }

        return new SearchRequest
        {
            Logs = preset.Logs ?? new List<string>(),
            SharedEventIdText = preset.EventIds,
            ChannelPlan = plan,
            TimeRange = range,
            CustomStart = preset.CustomStart,
            CustomEnd = preset.CustomEnd,
            Levels = levels,
            Provider = preset.Provider,
            Keyword = preset.Keyword,
            MaxResults = preset.MaxResults,
            Now = now
        };
    }
}
