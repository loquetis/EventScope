using System.Text.Json;
using EventScope.Core;

namespace EventScope.Tests;

public class MatchSearchAndSummaryTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 19, 12, 0, 0, TimeSpan.Zero);

    private static EventRecord Ev(
        int id,
        EventLevel level,
        string log,
        string source,
        string message,
        double hoursAgo = 1,
        string? computer = null,
        string task = "None",
        Dictionary<string, string>? data = null) => new()
    {
        TimeCreated = Now.AddHours(-hoursAgo),
        Level = level,
        EventId = id,
        LogName = log,
        Source = source,
        Message = message,
        Computer = computer ?? "NW-DC01.northwind.local",
        TaskCategory = task,
        Data = data ?? EventRecord.EmptyData
    };

    private static EventQuery SystemQuery(string? ids = null, params EventLevel[] levels) => new()
    {
        Channels = [new ChannelQuery { LogName = "System", EventIds = EventIdFilter.Parse(ids) }],
        Levels = levels,
        StartUtc = Now.AddDays(-7),
        EndUtc = Now,
        MaxResults = 100
    };

    [Fact]
    public void Level_time_provider_keyword_and_log_filters()
    {
        var events = new[]
        {
            Ev(41, EventLevel.Critical, "System", "Microsoft-Windows-Kernel-Power", "power loss"),
            Ev(1000, EventLevel.Error, "Application", "Application Error", "Faulting application"),
            Ev(7, EventLevel.Warning, "System", "disk", "bad block", hoursAgo: 2),
            Ev(12, EventLevel.Information, "System", "Kernel-General", "started", hoursAgo: 200),
            Ev(4625, EventLevel.LogAlways, "Security", "Microsoft-Windows-Security-Auditing", "failed logon for j.harper")
        };

        var errors = EventSearch.Execute(events, new EventQuery
        {
            Channels = [new ChannelQuery { LogName = "System" }, new ChannelQuery { LogName = "Application" }, new ChannelQuery { LogName = "Security" }],
            Levels = [EventLevel.Error, EventLevel.Critical],
            MaxResults = 20
        });
        Assert.Equal([41, 1000], errors.Select(record => record.EventId).ToArray());

        var audit = EventSearch.Execute(events, new EventQuery
        {
            Channels = [new ChannelQuery { LogName = "Security" }],
            Levels = [EventLevel.Information],
            MaxResults = 20
        });
        Assert.Equal([4625], audit.Select(record => record.EventId).ToArray());

        var recentDisk = SystemQuery();
        recentDisk.ProviderContains = "DISK";
        recentDisk.Keyword = "BLOCK";
        var disk = EventSearch.Execute(events, recentDisk);
        Assert.Equal([7], disk.Select(record => record.EventId).ToArray());

        var tooOld = SystemQuery();
        Assert.DoesNotContain(EventSearch.Execute(events, tooOld), record => record.EventId == 12);
    }

    [Fact]
    public void Time_bounds_are_inclusive()
    {
        var onStart = Ev(1, EventLevel.Information, "System", "src", "edge");
        onStart = new EventRecord { TimeCreated = Now.AddHours(-1), EventId = 1, LogName = "System", Message = "edge" };
        var before = new EventRecord { TimeCreated = Now.AddHours(-1).AddTicks(-1), EventId = 2, LogName = "System", Message = "before" };
        var query = new EventQuery
        {
            Channels = [new ChannelQuery { LogName = "System" }],
            StartUtc = Now.AddHours(-1),
            EndUtc = Now,
            MaxResults = 10
        };
        var found = EventSearch.Execute([before, onStart], query);
        Assert.Equal([1], found.Select(record => record.EventId).ToArray());
    }

    [Fact]
    public void Data_filter_requires_every_field()
    {
        var rdp = Ev(4624, EventLevel.LogAlways, "Security", "auditing", "rdp", data: new Dictionary<string, string> { ["LogonType"] = "10" });
        var network = Ev(4624, EventLevel.LogAlways, "Security", "auditing", "net", data: new Dictionary<string, string> { ["LogonType"] = "3" });
        var query = new EventQuery
        {
            Channels =
            [
                new ChannelQuery
                {
                    LogName = "Security",
                    EventIds = EventIdFilter.Parse("4624"),
                    DataMatches = [new DataMatch("logontype", "10")]
                }
            ],
            MaxResults = 10
        };
        Assert.Single(EventSearch.Execute([rdp, network], query));
        Assert.Equal("10", EventSearch.Execute([rdp, network], query)[0].Data["LogonType"]);
    }

    [Fact]
    public void Max_results_keeps_the_newest()
    {
        var events = Enumerable.Range(0, 10).Select(index => Ev(index, EventLevel.Information, "System", "src", "m", hoursAgo: index)).ToList();
        var query = SystemQuery();
        query.MaxResults = 3;
        var found = EventSearch.Execute(events, query);
        Assert.Equal([0, 1, 2], found.Select(record => record.EventId).ToArray());
    }

    [Fact]
    public void Summary_counts_levels_ids_sources_and_top_errors()
    {
        var events = new[]
        {
            Ev(41, EventLevel.Critical, "System", "Microsoft-Windows-Kernel-Power", "The system has rebooted\r\nmore"),
            Ev(41, EventLevel.Critical, "System", "Microsoft-Windows-Kernel-Power", "The system has rebooted"),
            Ev(1000, EventLevel.Error, "Application", "Application Error", "Faulting application name: Contoso.Inventory.exe"),
            Ev(7, EventLevel.Warning, "System", "disk", "bad block"),
            Ev(4625, EventLevel.LogAlways, "Security", "Microsoft-Windows-Security-Auditing", "failed"),
            Ev(100, EventLevel.Verbose, "Application", "Contoso.Inventory", "trace")
        };
        var report = SummaryBuilder.Build(events);
        Assert.Equal(6, report.Total);
        Assert.Equal(5, report.ByLevel.Count);
        Assert.Equal(2, report.ByLevel.Single(bucket => bucket.Key == "Critical").Count);
        Assert.Equal(1, report.ByLevel.Single(bucket => bucket.Key == "Error").Count);
        Assert.Equal(1, report.ByLevel.Single(bucket => bucket.Key == "Warning").Count);
        Assert.Equal(1, report.ByLevel.Single(bucket => bucket.Key == "Information").Count);
        Assert.Equal(1, report.ByLevel.Single(bucket => bucket.Key == "Verbose").Count);
        Assert.Equal("41", report.ByEventId[0].Key);
        Assert.Equal(2, report.ByEventId[0].Count);
        Assert.StartsWith("The system has rebooted", report.ByEventId[0].Sample, StringComparison.Ordinal);
        Assert.Equal("Microsoft-Windows-Kernel-Power", report.BySource[0].Key);
        Assert.Equal("41 · Microsoft-Windows-Kernel-Power", report.TopErrors[0].Key);
        Assert.Equal(2, report.TopErrors[0].Count);
        Assert.DoesNotContain(report.TopErrors, bucket => bucket.Key.StartsWith("4625", StringComparison.Ordinal));
    }

    [Fact]
    public void Empty_summary_still_lists_every_level()
    {
        var report = SummaryBuilder.Build([]);
        Assert.Equal(0, report.Total);
        Assert.Equal(5, report.ByLevel.Count);
        Assert.All(report.ByLevel, bucket => Assert.Equal(0, bucket.Count));
        Assert.Empty(report.TopErrors);
    }
}

public class ExportPresetAndTextTests
{
    [Fact]
    public void Csv_quotes_commas_newlines_and_guards_formulas()
    {
        var record = new EventRecord
        {
            TimeCreated = new DateTimeOffset(2026, 10, 18, 15, 4, 5, TimeSpan.Zero),
            Level = EventLevel.Error,
            EventId = 1000,
            Source = "Application Error",
            LogName = "Application",
            Computer = "NW-WS-14",
            TaskCategory = "Crash, hang",
            RecordId = 42,
            Message = "=cmd|'/c calc'!\r\nHe said \"hi\""
        };
        var csv = CsvExporter.Export([record]);
        Assert.StartsWith("TimeCreated,Level,EventId,Source,Log,Computer,TaskCategory,RecordId,Message\r\n", csv, StringComparison.Ordinal);
        Assert.Contains("2026-10-18T15:04:05.0000000+00:00", csv, StringComparison.Ordinal);
        Assert.Contains("\"Crash, hang\"", csv, StringComparison.Ordinal);
        Assert.Contains("'=cmd|'/c calc'!", csv, StringComparison.Ordinal);
        Assert.Contains("He said \"\"hi\"\"", csv, StringComparison.Ordinal);
        Assert.Contains(",1000,", csv, StringComparison.Ordinal);
        Assert.Contains(",42,", csv, StringComparison.Ordinal);
    }

    [Fact]
    public void Csv_empty_list_is_just_the_header()
    {
        var csv = CsvExporter.Export([]);
        Assert.Equal(string.Join(",", CsvExporter.Headers) + "\r\n", csv);
    }

    [Fact]
    public void Json_uses_camel_case_and_omits_null_record_id()
    {
        var record = new EventRecord
        {
            TimeCreated = new DateTimeOffset(2026, 10, 18, 1, 0, 0, TimeSpan.Zero),
            Level = EventLevel.Warning,
            EventId = 7,
            Source = "disk",
            LogName = "System",
            Computer = "NW-FS02",
            Message = "bad block",
            Data = new Dictionary<string, string> { ["Device"] = "Harddisk0" }
        };
        var json = JsonExporter.Export([record]);
        using var document = JsonDocument.Parse(json);
        var row = document.RootElement[0];
        Assert.Equal(7, row.GetProperty("eventId").GetInt32());
        Assert.Equal("Warning", row.GetProperty("level").GetString());
        Assert.Equal(3, row.GetProperty("levelCode").GetInt32());
        Assert.Equal("Harddisk0", row.GetProperty("data").GetProperty("Device").GetString());
        Assert.False(row.TryGetProperty("recordId", out _));
        Assert.Contains("\"message\": \"bad block\"", json, StringComparison.Ordinal);
    }

    [Fact]
    public void Preset_roundtrip_keeps_the_channel_plan_and_drops_passwords()
    {
        var request = QuickViewCatalog.Find("rdp-logons")!.ToSearchRequest(DateTimeOffset.UnixEpoch);
        var preset = PresetSerializer.FromSearch("RDP desk", request, "NW-DC01", 50, "display");
        var json = PresetSerializer.Serialize(preset);
        Assert.DoesNotContain("password", json, StringComparison.OrdinalIgnoreCase);
        var loaded = PresetSerializer.Deserialize(json);
        Assert.Equal("RDP desk", loaded.Name);
        Assert.Equal(1, loaded.Version);
        Assert.Equal("NW-DC01", loaded.Computer);
        Assert.Equal(50, loaded.PageSize);
        var again = PresetSerializer.ToSearch(loaded, DateTimeOffset.UnixEpoch);
        Assert.Equal(3, again.ChannelPlan!.Count);
        Assert.Equal("10", again.ChannelPlan[0].DataMatches[0].Value);
        Assert.Equal(TimeRangeKind.Last7Days, again.TimeRange);
    }

    [Fact]
    public void Preset_rejects_blank_unknown_version_and_bad_json()
    {
        Assert.Throws<PresetFormatException>(() => PresetSerializer.Deserialize(""));
        Assert.Throws<PresetFormatException>(() => PresetSerializer.Deserialize("{"));
        Assert.Throws<PresetFormatException>(() => PresetSerializer.Deserialize("{\"version\":2,\"name\":\"x\",\"timeRange\":\"LastHour\"}"));
        Assert.Throws<PresetFormatException>(() => PresetSerializer.Deserialize("{\"version\":1,\"name\":\"x\",\"timeRange\":\"Fortnight\"}"));
        var ignored = PresetSerializer.Deserialize("{\"version\":1,\"name\":\"Keep\",\"timeRange\":\"AnyTime\",\"password\":\"secret\"}");
        Assert.Equal("Keep", ignored.Name);
        Assert.Equal(nameof(TimeRangeKind.AnyTime), ignored.TimeRange);
    }

    [Fact]
    public void First_line_trims_and_truncates()
    {
        Assert.Equal("", MessageText.FirstLine(null));
        Assert.Equal("", MessageText.FirstLine("   \r\nrest"));
        Assert.Equal("An account failed to log on.", MessageText.FirstLine("  An account failed to log on.\r\n\r\nSubject:"));
        Assert.Equal(new string('a', MessageText.FirstLineLimit) + "…", MessageText.FirstLine(new string('a', 500)));
    }

    [Fact]
    public void Lookup_url_encodes_the_id_and_source()
    {
        var uri = EventLookup.BuildSearchUri(4625, "Microsoft-Windows-Security-Auditing");
        Assert.StartsWith("https://www.google.com/search?q=", uri.AbsoluteUri, StringComparison.Ordinal);
        Assert.Contains("4625", Uri.UnescapeDataString(uri.Query), StringComparison.Ordinal);
        Assert.Contains("Microsoft-Windows-Security-Auditing", Uri.UnescapeDataString(uri.Query), StringComparison.Ordinal);
        Assert.DoesNotContain(" ", uri.AbsoluteUri, StringComparison.Ordinal);
    }
}

public class PagingAccessAndNameTests
{
    [Fact]
    public void Pager_clamps_and_covers_the_tail()
    {
        var items = Enumerable.Range(1, 250).ToList();
        var first = ResultPager.Page(items, 0, 100);
        var middle = ResultPager.Page(items, 1, 100);
        var last = ResultPager.Page(items, 9, 100);
        var empty = ResultPager.Page(Array.Empty<int>(), 3, 25);
        Assert.Equal(3, first.PageCount);
        Assert.Equal(Enumerable.Range(1, 100), first.Items);
        Assert.Equal(Enumerable.Range(101, 100), middle.Items);
        Assert.Equal(2, last.PageIndex);
        Assert.Equal([201, 250], new[] { last.Items[0], last.Items[^1] });
        Assert.Equal(1, empty.PageCount);
        Assert.Empty(empty.Items);
        Assert.Throws<ArgumentOutOfRangeException>(() => ResultPager.Page(items, 0, 0));
    }

    [Fact]
    public void Sort_by_event_id_and_message_is_case_insensitive()
    {
        var events = new[]
        {
            new EventRecord { TimeCreated = DateTimeOffset.UnixEpoch, EventId = 30, Message = "zeta", Source = "b", LogName = "System" },
            new EventRecord { TimeCreated = DateTimeOffset.UnixEpoch.AddHours(1), EventId = 10, Message = "Alpha", Source = "a", LogName = "System" }
        };
        var byId = EventSorter.Sort(events, EventSortColumn.EventId, descending: false);
        var byMessage = EventSorter.Sort(events, EventSortColumn.Message, descending: false);
        Assert.Equal([10, 30], byId.Select(record => record.EventId).ToArray());
        Assert.Equal("Alpha", MessageText.FirstLine(byMessage[0].Message));
    }

    [Theory]
    [InlineData(null, "NW-DC01", true)]
    [InlineData(".", "NW-DC01", true)]
    [InlineData("localhost", "NW-DC01", true)]
    [InlineData("(local)", "NW-DC01", true)]
    [InlineData("nw-dc01", "NW-DC01.northwind.local", true)]
    [InlineData("NW-DC01.northwind.local", "NW-DC01", true)]
    [InlineData("NW-FS02", "NW-DC01.northwind.local", false)]
    public void Local_computer_names(string? computer, string local, bool isLocal)
    {
        Assert.Equal(isLocal, ComputerName.IsLocal(computer, local));
    }

    [Fact]
    public void Credential_splitter_accepts_domain_user_and_upn()
    {
        var down = CredentialUser.Split("IGNORED", @"NORTHWIND\j.harper");
        var upn = CredentialUser.Split(null, "j.harper@northwind.local");
        var plain = CredentialUser.Split(" NORTHWIND ", " j.harper ");
        Assert.Equal(new CredentialParts("NORTHWIND", "j.harper"), down);
        Assert.Null(upn.Domain);
        Assert.Equal("j.harper@northwind.local", upn.User);
        Assert.Equal(new CredentialParts("NORTHWIND", "j.harper"), plain);
        Assert.Throws<InvalidQueryException>(() => CredentialUser.Split(null, " "));
        Assert.Throws<InvalidQueryException>(() => CredentialUser.Split(null, @"\j.harper"));
    }

    [Fact]
    public void Launch_options_see_only_the_demo_flag()
    {
        Assert.False(LaunchOptions.Parse(Array.Empty<string>()).Demo);
        Assert.False(LaunchOptions.Parse(["--help"]).Demo);
        Assert.True(LaunchOptions.Parse(["--demo"]).Demo);
        Assert.True(LaunchOptions.Parse(["--Demo"]).Demo);
        Assert.True(LaunchOptions.Parse(["EventScope.exe", "--demo"]).Demo);
    }

    [Theory]
    [InlineData("Access is denied", false, AccessProblem.NeedsAdministrator)]
    [InlineData("UnauthorizedAccessException: Access is denied", false, AccessProblem.NeedsAdministrator)]
    [InlineData("Access is denied", true, AccessProblem.RemoteBlocked)]
    [InlineData("The RPC server is unavailable. (0x800706BA)", true, AccessProblem.RemoteBlocked)]
    [InlineData("The network path was not found", true, AccessProblem.RemoteBlocked)]
    [InlineData("The log was not found", false, AccessProblem.Other)]
    [InlineData("", true, AccessProblem.Other)]
    public void Access_classifier(string message, bool remote, AccessProblem expected)
    {
        Assert.Equal(expected, EventAccessClassifier.Classify(message, remote));
    }

    [Fact]
    public void Access_messages_name_security_and_the_firewall_rule()
    {
        var security = EventAccessMessages.For(AccessProblem.NeedsAdministrator, true, null, null);
        var remote = EventAccessMessages.For(AccessProblem.RemoteBlocked, false, "NW-FS02", "RPC server is unavailable");
        Assert.Contains("Security log", security, StringComparison.Ordinal);
        Assert.Contains("Restart as administrator", security, StringComparison.Ordinal);
        Assert.Contains("NW-FS02", remote, StringComparison.Ordinal);
        Assert.Contains("Remote Event Log Management", remote, StringComparison.Ordinal);
        Assert.Contains("RPC server is unavailable", remote, StringComparison.Ordinal);
    }

    [Fact]
    public void Classic_logs_sort_ahead_of_channels_and_search_is_case_insensitive()
    {
        var sorted = ChannelCatalog.Sort(["Microsoft-Windows-Ntfs/Operational", "setup", "Security", "Application", "System", "System"]);
        Assert.Equal(["System", "Application", "Security", "setup", "Microsoft-Windows-Ntfs/Operational"], sorted);
        var filtered = ChannelCatalog.Filter(sorted, "NTFS");
        Assert.Equal(["Microsoft-Windows-Ntfs/Operational"], filtered);
        Assert.Equal("No logs selected", ChannelCatalog.Summarize([]));
        Assert.Equal("System, Application", ChannelCatalog.Summarize(["System", "Application"]));
        Assert.Contains("5 logs:", ChannelCatalog.Summarize(["a", "b", "c", "d", "e"]), StringComparison.Ordinal);
    }
}

public class XmlAndDemoTests
{
    private static readonly DateTimeOffset Now = new(2026, 10, 19, 12, 0, 0, TimeSpan.Zero);

    [Fact]
    public void Parses_a_security_event_with_qualifiers_rendering_and_data()
    {
        const string xml = """
            <Event xmlns="http://schemas.microsoft.com/win/2004/08/events/event">
              <System>
                <Provider Name="Microsoft-Windows-Security-Auditing"/>
                <EventID Qualifiers="0">4625</EventID>
                <Level>0</Level>
                <TimeCreated SystemTime="2026-10-18T15:04:05.1234567Z"/>
                <EventRecordID>99</EventRecordID>
                <Channel>Security</Channel>
                <Computer>NW-DC01.northwind.local</Computer>
              </System>
              <EventData>
                <Data Name="TargetUserName">j.harper</Data>
                <Data Name="LogonType">3</Data>
              </EventData>
              <RenderingInfo Culture="en-US">
                <Message>An account failed to log on.</Message>
                <Level>Information</Level>
                <Task>Logon</Task>
              </RenderingInfo>
            </Event>
            """;
        var record = EventXml.Parse(xml);
        Assert.Equal(4625, record.EventId);
        Assert.Equal(EventLevel.LogAlways, record.Level);
        Assert.Equal("Security", record.LogName);
        Assert.Equal("j.harper", record.Data["TargetUserName"]);
        Assert.Equal("Logon", record.TaskCategory);
        Assert.Equal("An account failed to log on.", record.Message);
        Assert.Equal(99, record.RecordId);
        Assert.Equal(new DateTimeOffset(2026, 10, 18, 15, 4, 5, 123, TimeSpan.Zero).AddTicks(4567), record.TimeCreated);
    }

    [Fact]
    public void Missing_optional_fields_default_and_broken_xml_is_explained()
    {
        const string xml = """
            <Event xmlns="http://schemas.microsoft.com/win/2004/08/events/event">
              <System>
                <Provider Name="disk"/>
                <EventID>7</EventID>
                <Level>9</Level>
                <TimeCreated SystemTime="2026-10-18T00:00:00Z"/>
                <Channel>System</Channel>
              </System>
            </Event>
            """;
        var record = EventXml.Parse(xml);
        Assert.Equal(EventLevel.Information, record.Level);
        Assert.Equal("", record.Message);
        Assert.Equal("", record.Computer);
        Assert.Equal("", record.TaskCategory);
        Assert.Null(record.RecordId);
        Assert.Empty(record.Data);
        var invalid = Assert.Throws<EventXmlException>(() => EventXml.Parse("<Event>"));
        Assert.Contains("not valid", invalid.Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("empty", Assert.Throws<EventXmlException>(() => EventXml.Parse(" ")).Message, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("EventID", Assert.Throws<EventXmlException>(() => EventXml.Parse("<Event xmlns='http://schemas.microsoft.com/win/2004/08/events/event'><System><TimeCreated SystemTime='2026-10-18T00:00:00Z'/></System></Event>")).Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Writer_roundtrip_and_pretty_print()
    {
        var xml = EventXml.Create("System", "disk", 7, EventLevel.Warning, Now, "NW-FS02", 5, "None",
            new Dictionary<string, string> { ["Device"] = "Harddisk0" }, "bad block");
        var record = EventXml.Parse(xml);
        Assert.Equal(7, record.EventId);
        Assert.Equal(EventLevel.Warning, record.Level);
        Assert.Equal("disk", record.Source);
        Assert.Equal("Harddisk0", record.Data["Device"]);
        Assert.Equal("bad block", record.Message);
        var pretty = EventXml.FormatPretty(xml);
        Assert.Contains("\n", pretty, StringComparison.Ordinal);
        Assert.Equal("not xml", EventXml.FormatPretty("not xml"));
        Assert.Equal("", EventXml.FormatPretty(null));
    }

    [Fact]
    public void Demo_events_are_deterministic_and_cover_quick_views()
    {
        var first = DemoEventGenerator.Create(Now);
        var second = DemoEventGenerator.Create(Now);
        Assert.True(first.Count > 80);
        Assert.Equal(first.Count, second.Count);
        Assert.Equal(
            first.Select(record => (record.EventId, record.TimeCreated, record.Message, record.LogName)),
            second.Select(record => (record.EventId, record.TimeCreated, record.Message, record.LogName)));
        Assert.All(first, record =>
        {
            Assert.False(string.IsNullOrWhiteSpace(record.Message));
            Assert.False(string.IsNullOrWhiteSpace(record.Source));
            Assert.InRange(record.TimeCreated, Now.AddDays(-30), Now);
            Assert.Contains(record.EventId.ToString(), record.Xml, StringComparison.Ordinal);
        });
        Assert.Equal(4, first.Count(record => record.EventId == 4625));
        Assert.Contains(first, record => record.Message.Contains("j.harper", StringComparison.Ordinal) && record.EventId == 4625);

        var source = new DemoEventLogSource(first);
        Assert.Equal("System", source.GetChannelNames(new SessionRequest(), CancellationToken.None)[0]);
        foreach (var view in QuickViewCatalog.All)
        {
            var query = SearchRequestCompiler.Compile(view.ToSearchRequest(Now));
            var result = source.Query(query, new SessionRequest(), null, CancellationToken.None);
            Assert.NotEmpty(result.Events);
            Assert.True(result.Events.Count <= query.MaxResults);
        }
    }

    [Fact]
    public void Quick_views_name_the_nine_investigations_and_build_exact_filters()
    {
        Assert.Equal(9, QuickViewCatalog.All.Count);
        Assert.Equal(
            ["Unexpected shutdowns", "Failed logons", "Account lockouts", "Service failures", "Disk / NTFS", "Windows Update", "Application crashes", "Logon / logoff", "RDP logons"],
            QuickViewCatalog.All.Select(view => view.Name).ToArray());

        var failed = QuickViewCatalog.Find("failed-logons")!;
        Assert.Equal("Security", failed.Channels[0].LogName);
        Assert.Equal("4625", failed.Channels[0].EventIdText);
        Assert.Contains("6008", QuickViewCatalog.Find("unexpected-shutdown")!.Channels[0].EventIdText, StringComparison.Ordinal);
        Assert.Contains("41", QuickViewCatalog.Find("unexpected-shutdown")!.Channels[0].EventIdText, StringComparison.Ordinal);
        Assert.Contains("1001", QuickViewCatalog.Find("unexpected-shutdown")!.Channels[0].EventIdText, StringComparison.Ordinal);
        Assert.Contains("1074", QuickViewCatalog.Find("unexpected-shutdown")!.Channels[0].EventIdText, StringComparison.Ordinal);
        Assert.Equal("7000-7034", QuickViewCatalog.Find("service-failures")!.Channels[0].EventIdText);

        var now = Now;
        var shutdowns = EventSearch.Execute(DemoEventGenerator.Create(now), SearchRequestCompiler.Compile(QuickViewCatalog.Find("unexpected-shutdown")!.ToSearchRequest(now)));
        Assert.Equal(7, shutdowns.Count);
        Assert.Equal(5, EventSearch.Execute(DemoEventGenerator.Create(now), SearchRequestCompiler.Compile(QuickViewCatalog.Find("service-failures")!.ToSearchRequest(now))).Count);
        Assert.Equal(5, EventSearch.Execute(DemoEventGenerator.Create(now), SearchRequestCompiler.Compile(QuickViewCatalog.Find("disk-ntfs")!.ToSearchRequest(now))).Count);
        Assert.Equal(4, EventSearch.Execute(DemoEventGenerator.Create(now), SearchRequestCompiler.Compile(QuickViewCatalog.Find("failed-logons")!.ToSearchRequest(now))).Count);
        Assert.Equal(3, EventSearch.Execute(DemoEventGenerator.Create(now), SearchRequestCompiler.Compile(QuickViewCatalog.Find("application-crashes")!.ToSearchRequest(now))).Count);
        Assert.Equal(3, EventSearch.Execute(DemoEventGenerator.Create(now), SearchRequestCompiler.Compile(QuickViewCatalog.Find("windows-update")!.ToSearchRequest(now))).Count);

        var rdp = EventSearch.Execute(DemoEventGenerator.Create(now), SearchRequestCompiler.Compile(QuickViewCatalog.Find("rdp-logons")!.ToSearchRequest(now)));
        Assert.Equal(5, rdp.Count);
        Assert.DoesNotContain(rdp, record => record.EventId == 4624 && record.Data.TryGetValue("LogonType", out var type) && type == "3");
        Assert.Contains(rdp, record => record.EventId == 4624 && record.Data["LogonType"] == "10");
        Assert.Contains(rdp, record => record.EventId == 1149);

        var history = EventSearch.Execute(DemoEventGenerator.Create(now), SearchRequestCompiler.Compile(QuickViewCatalog.Find("logon-history")!.ToSearchRequest(now)));
        Assert.All(history, record => Assert.Contains(record.EventId, new[] { 4624, 4634 }));
        Assert.NotEmpty(history);
    }

    [Fact]
    public void App_identity_is_version_1_0_0()
    {
        Assert.Equal("EventScope", AppInfo.Name);
        Assert.Equal("1.0.0", AppInfo.Version);
        Assert.False(string.IsNullOrWhiteSpace(AppInfo.Tagline));
        Assert.Contains("FolderScope", AppInfo.Family, StringComparison.Ordinal);
        Assert.Contains("NetScope", AppInfo.Family, StringComparison.Ordinal);
        Assert.Contains("ADScope", AppInfo.Family, StringComparison.Ordinal);
    }

    [Fact]
    public void Demo_source_reports_cancellation()
    {
        var source = new DemoEventLogSource(Now);
        using var cancelled = new CancellationTokenSource();
        cancelled.Cancel();
        Assert.Throws<OperationCanceledException>(() => source.Query(
            new EventQuery { Channels = [new ChannelQuery { LogName = "System" }], MaxResults = 10 },
            new SessionRequest(),
            null,
            cancelled.Token));
    }
}
