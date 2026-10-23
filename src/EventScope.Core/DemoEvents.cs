namespace EventScope.Core;

public interface IEventLogSource
{
    IReadOnlyList<string> GetChannelNames(SessionRequest session, CancellationToken cancellationToken);

    EventReadResult Query(
        EventQuery query,
        SessionRequest session,
        IProgress<ReadProgress>? progress,
        CancellationToken cancellationToken);
}

public static class DemoEventGenerator
{
    public const int Seed = 20261019;

    public static IReadOnlyList<string> Channels { get; } = ChannelCatalog.Sort(
    [
        "Application",
        "Security",
        "Setup",
        "System",
        "Microsoft-Windows-Diagnostics-Performance/Operational",
        "Microsoft-Windows-DNS-Client/Operational",
        "Microsoft-Windows-GroupPolicy/Operational",
        "Microsoft-Windows-Kernel-Power/Thermal-Operational",
        "Microsoft-Windows-Ntfs/Operational",
        "Microsoft-Windows-TaskScheduler/Operational",
        "Microsoft-Windows-TerminalServices-LocalSessionManager/Operational",
        "Microsoft-Windows-TerminalServices-RemoteConnectionManager/Operational",
        "Microsoft-Windows-WindowsUpdateClient/Operational",
        "Microsoft-Windows-Winlogon/Operational",
        "Microsoft-Windows-WLAN-AutoConfig/Operational"
    ]);

    public static IReadOnlyList<EventRecord> Create(DateTimeOffset now)
    {
        var drafts = new List<Draft>();
        AddSignatures(drafts);
        AddFiller(drafts);
        drafts.Sort(static (left, right) => left.HoursAgo.CompareTo(right.HoursAgo));

        var records = new List<EventRecord>(drafts.Count);
        var recordId = 88_000L;
        foreach (var draft in drafts)
        {
            var time = now.AddHours(-draft.HoursAgo);
            var data = draft.Data ?? new Dictionary<string, string>();
            var xml = EventXml.Create(
                draft.Log,
                draft.Source,
                draft.Id,
                draft.Level,
                time,
                draft.Computer,
                recordId,
                draft.Task,
                data,
                draft.Message);
            records.Add(new EventRecord
            {
                TimeCreated = time,
                Level = draft.Level,
                EventId = draft.Id,
                Source = draft.Source,
                LogName = draft.Log,
                Computer = draft.Computer,
                TaskCategory = draft.Task,
                Message = draft.Message,
                Xml = xml,
                RecordId = recordId,
                Data = data
            });
            recordId++;
        }

        return records;
    }

    private static void AddSignatures(List<Draft> drafts)
    {
        const string Dc = "NW-DC01.northwind.local";
        const string Fs = "NW-FS02.northwind.local";
        const string Ws = "NW-WS-14.northwind.local";
        const string Lap = "NW-LAP-07.northwind.local";

        drafts.Add(Sys(0.20, 4625, EventLevel.LogAlways, "Security", "Microsoft-Windows-Security-Auditing", "Logon", Dc,
            FailedLogon("j.harper", "NW-LAP-07", "10.8.24.31", "3"),
            Data(("TargetUserName", "j.harper"), ("LogonType", "3"), ("IpAddress", "10.8.24.31"))));

        drafts.Add(Sys(0.55, 41, EventLevel.Critical, "System", "Microsoft-Windows-Kernel-Power", "Power", Dc,
            "The system has rebooted without cleanly shutting down first. This error could be caused if the system stopped responding, crashed, or lost power unexpectedly.\r\nBugcheckCode 59\r\nPowerButtonTimestamp 0"));

        drafts.Add(Sys(1.10, 1000, EventLevel.Error, "Application", "Application Error", "Application Crashing Events", Ws,
            "Faulting application name: Contoso.Inventory.exe, version: 4.2.1.0, time stamp: 0x66ab1200\r\nFaulting module name: Contoso.Inventory.exe, version: 4.2.1.0, time stamp: 0x66ab1200\r\nException code: 0xc0000409\r\nFault offset: 0x00000000000ab210\r\nFaulting process id: 0x1a4c\r\nFaulting application path: C:\\Program Files\\Contoso\\Inventory\\Contoso.Inventory.exe\r\nFaulting package-relative application ID: "));

        drafts.Add(Sys(1.55, 7031, EventLevel.Error, "System", "Service Control Manager", "None", Fs,
            "The Print Spooler service terminated unexpectedly. It has done this 1 time(s). The following corrective action will be taken in 60000 milliseconds: Restart the service."));

        drafts.Add(Sys(2.05, 4740, EventLevel.LogAlways, "Security", "Microsoft-Windows-Security-Auditing", "Account Lockout", Dc,
            "A user account was locked out.\r\n\r\nSubject:\r\n\tSecurity ID:\t\tS-1-5-18\r\n\tAccount Name:\t\tNW-DC01$\r\n\tAccount Domain:\t\tNORTHWIND\r\n\r\nAccount That Was Locked Out:\r\n\tAccount Name:\t\tm.okonkwo\r\n\tAccount Domain:\t\tNORTHWIND\r\n\r\nAdditional Information:\r\n\tCaller Computer Name:\tNW-LAP-07",
            Data(("TargetUserName", "m.okonkwo"))));

        drafts.Add(Sys(2.60, 55, EventLevel.Error, "System", "Ntfs", "None", Fs,
            "The file system structure on the disk is corrupt and unusable. Please run the chkdsk utility on the volume C:."));

        drafts.Add(Sys(3.15, 6008, EventLevel.Error, "System", "EventLog", "None", Dc,
            "The previous system shutdown at 9:14:02 PM on 10/18/2026 was unexpected."));

        drafts.Add(Sys(3.70, 4624, EventLevel.LogAlways, "Security", "Microsoft-Windows-Security-Auditing", "Logon", Dc,
            SuccessLogon("a.chen", "10", "10.8.24.16", "NW-LAP-07"),
            Data(("TargetUserName", "a.chen"), ("LogonType", "10"), ("IpAddress", "10.8.24.16"))));

        drafts.Add(Sys(3.72, 21, EventLevel.Information, "Microsoft-Windows-TerminalServices-LocalSessionManager/Operational",
            "Microsoft-Windows-TerminalServices-LocalSessionManager", "None", Dc,
            "Remote Desktop Services: Session logon succeeded:\r\n\r\nUser: a.chen\r\nSession ID: 3\r\nSource Network Address: 10.8.24.16"));

        drafts.Add(Sys(3.74, 1149, EventLevel.Information, "Microsoft-Windows-TerminalServices-RemoteConnectionManager/Operational",
            "Microsoft-Windows-TerminalServices-RemoteConnectionManager", "None", Dc,
            "Remote Desktop Services: User authentication succeeded:\r\n\r\nUser: NORTHWIND\\a.chen\r\nDomain: NORTHWIND\r\nSource Network Address: 10.8.24.16"));

        drafts.Add(Sys(4.20, 1002, EventLevel.Error, "Application", "Application Hang", "Application Crashing Events", Ws,
            "The program Contoso.Inventory.exe version 4.2.1.0 stopped interacting with Windows and was closed. To see if more information about the problem is available, check the problem history in the Security and Maintenance control panel."));

        drafts.Add(Sys(4.80, 7000, EventLevel.Error, "System", "Service Control Manager", "None", Fs,
            "The DemoBackupAgent service failed to start due to the following error:\r\nThe system cannot find the file specified."));

        drafts.Add(Sys(5.30, 7, EventLevel.Warning, "System", "disk", "None", Fs,
            "The device, \\Device\\Harddisk0\\DR0, has a bad block."));

        drafts.Add(Sys(5.90, 1074, EventLevel.Information, "System", "User32", "None", Dc,
            "The process C:\\Windows\\System32\\shutdown.exe (NW-DC01) has initiated the restart of computer NW-DC01 on behalf of user NORTHWIND\\j.harper for the following reason: Operating System: Reconfiguration (Planned)\r\n Reason Code: 0x80020004\r\n Shutdown Type: restart\r\n Comment: Monthly patching window"));

        drafts.Add(Sys(6.40, 4624, EventLevel.LogAlways, "Security", "Microsoft-Windows-Security-Auditing", "Logon", Dc,
            SuccessLogon("j.harper", "3", "10.8.24.31", "NW-LAP-07"),
            Data(("TargetUserName", "j.harper"), ("LogonType", "3"), ("IpAddress", "10.8.24.31"))));

        drafts.Add(Sys(7.05, 4634, EventLevel.LogAlways, "Security", "Microsoft-Windows-Security-Auditing", "Logoff", Dc,
            "An account was logged off.\r\n\r\nSubject:\r\n\tAccount Name:\t\tj.harper\r\n\tAccount Domain:\t\tNORTHWIND\r\n\tLogon ID:\t\t0x4c2d1a",
            Data(("TargetUserName", "j.harper"))));

        drafts.Add(Sys(7.60, 1001, EventLevel.Error, "System", "Microsoft-Windows-WER-SystemErrorReporting", "None", Dc,
            "The computer has rebooted from a bugcheck. The bugcheck was: 0x0000003b (0x00000000c0000005, 0xfffff80012345678, 0xfffff80087654321, 0xffffa80a00001234). A dump was saved in: C:\\Windows\\Minidumps\\101826-14821-01.dmp."));

        drafts.Add(Sys(8.20, 7023, EventLevel.Error, "System", "Service Control Manager", "None", Ws,
            "The Windows Search service terminated with the following error:\r\nThe data is invalid."));

        drafts.Add(Sys(8.80, 20, EventLevel.Error, "Microsoft-Windows-WindowsUpdateClient/Operational",
            "Microsoft-Windows-WindowsUpdateClient", "Windows Update Agent", Ws,
            "Installation Failure: Windows failed to install the following update with error 0x80070020: 2026-10 Cumulative Update for Windows 11 Version 24H2 for x64-based Systems (KB5039999)."));

        drafts.Add(Sys(9.10, 2, EventLevel.Information, "Setup", "Microsoft-Windows-Servicing", "None", Dc,
            "Package Microsoft-Windows-ServicingStack-Base was successfully changed to the Installed state."));

        drafts.Add(Sys(9.40, 4625, EventLevel.LogAlways, "Security", "Microsoft-Windows-Security-Auditing", "Logon", Dc,
            FailedLogon("svc-backup", "NW-FS02", "10.8.20.12", "3"),
            Data(("TargetUserName", "svc-backup"), ("LogonType", "3"), ("IpAddress", "10.8.20.12"))));

        drafts.Add(Sys(10.2, 11, EventLevel.Error, "System", "disk", "None", Fs,
            "The driver detected a controller error on \\Device\\Harddisk1\\DR1."));

        drafts.Add(Sys(11.4, 7009, EventLevel.Error, "System", "Service Control Manager", "None", Fs,
            "A timeout was reached (30000 milliseconds) while waiting for the DemoBackupAgent service to connect."));

        drafts.Add(Sys(12.8, 51, EventLevel.Warning, "System", "disk", "None", Fs,
            "An error was detected on device \\Device\\Harddisk0\\DR0 during a paging operation."));

        drafts.Add(Sys(14.1, 4624, EventLevel.LogAlways, "Security", "Microsoft-Windows-Security-Auditing", "Logon", Dc,
            SuccessLogon("m.okonkwo", "3", "10.8.24.44", "NW-WS-14"),
            Data(("TargetUserName", "m.okonkwo"), ("LogonType", "3"), ("IpAddress", "10.8.24.44"))));

        drafts.Add(Sys(15.5, 4634, EventLevel.LogAlways, "Security", "Microsoft-Windows-Security-Auditing", "Logoff", Dc,
            "An account was logged off.\r\n\r\nSubject:\r\n\tAccount Name:\t\tm.okonkwo\r\n\tAccount Domain:\t\tNORTHWIND",
            Data(("TargetUserName", "m.okonkwo"))));

        drafts.Add(Sys(18.0, 4625, EventLevel.LogAlways, "Security", "Microsoft-Windows-Security-Auditing", "Logon", Dc,
            FailedLogon("a.chen", "NW-LAP-07", "10.8.24.16", "10"),
            Data(("TargetUserName", "a.chen"), ("LogonType", "10"), ("IpAddress", "10.8.24.16"))));

        drafts.Add(Sys(22.0, 153, EventLevel.Warning, "System", "disk", "None", Lap,
            "The IO operation at logical block address 0x1a2b3c for Disk 0 was retried."));

        drafts.Add(Sys(26.0, 4740, EventLevel.LogAlways, "Security", "Microsoft-Windows-Security-Auditing", "Account Lockout", Dc,
            "A user account was locked out.\r\n\r\nAccount That Was Locked Out:\r\n\tAccount Name:\t\tsvc-backup\r\n\tAccount Domain:\t\tNORTHWIND\r\n\r\nCaller Computer Name:\tNW-FS02",
            Data(("TargetUserName", "svc-backup"))));

        drafts.Add(Sys(30.0, 4625, EventLevel.LogAlways, "Security", "Microsoft-Windows-Security-Auditing", "Logon", Dc,
            FailedLogon("guest.temp", "NW-WS-14", "10.8.24.90", "3"),
            Data(("TargetUserName", "guest.temp"), ("LogonType", "3"), ("IpAddress", "10.8.24.90"))));

        drafts.Add(Sys(36.0, 7034, EventLevel.Error, "System", "Service Control Manager", "None", Lap,
            "The DemoInventory service terminated unexpectedly. It has done this 3 time(s)."));

        drafts.Add(Sys(40.0, 1000, EventLevel.Error, "Application", "Application Error", "Application Crashing Events", Lap,
            "Faulting application name: ReportBuilder.exe, version: 9.0.3.0, time stamp: 0x671100aa\r\nFaulting module name: ntdll.dll, version: 10.0.26100.1\r\nException code: 0xc0000005\r\nFaulting application path: C:\\Users\\a.chen\\AppData\\Local\\Contoso\\ReportBuilder.exe"));

        drafts.Add(Sys(48.0, 31, EventLevel.Error, "Microsoft-Windows-WindowsUpdateClient/Operational",
            "Microsoft-Windows-WindowsUpdateClient", "Windows Update Agent", Ws,
            "Windows Update failed to download an update."));

        drafts.Add(Sys(60.0, 1074, EventLevel.Information, "System", "User32", "None", Ws,
            "The process C:\\Windows\\System32\\winlogon.exe (NW-WS-14) has initiated the power off of computer NW-WS-14 on behalf of user NORTHWIND\\a.chen for the following reason: No title for this reason could be found\r\n Shutdown Type: power off\r\n Comment: "));

        drafts.Add(Sys(72.0, 25, EventLevel.Information, "Microsoft-Windows-TerminalServices-LocalSessionManager/Operational",
            "Microsoft-Windows-TerminalServices-LocalSessionManager", "None", Dc,
            "Remote Desktop Services: Session reconnection succeeded:\r\n\r\nUser: j.harper\r\nSession ID: 2\r\nSource Network Address: 10.8.24.31"));

        drafts.Add(Sys(80.0, 4624, EventLevel.LogAlways, "Security", "Microsoft-Windows-Security-Auditing", "Logon", Dc,
            SuccessLogon("j.harper", "10", "10.8.24.31", "NW-LAP-07"),
            Data(("TargetUserName", "j.harper"), ("LogonType", "10"), ("IpAddress", "10.8.24.31"))));

        drafts.Add(Sys(120.0, 6008, EventLevel.Error, "System", "EventLog", "None", Fs,
            "The previous system shutdown at 2:02:11 AM on 10/14/2026 was unexpected."));

        drafts.Add(Sys(200.0, 41, EventLevel.Critical, "System", "Microsoft-Windows-Kernel-Power", "Power", Lap,
            "The system has rebooted without cleanly shutting down first. This error could be caused if the system stopped responding, crashed, or lost power unexpectedly."));

        drafts.Add(Sys(240.0, 20, EventLevel.Error, "Microsoft-Windows-WindowsUpdateClient/Operational",
            "Microsoft-Windows-WindowsUpdateClient", "Windows Update Agent", Dc,
            "Installation Failure: Windows failed to install the following update with error 0x80240034: Security Intelligence Update for Microsoft Defender Antivirus (KB2267602)."));

        drafts.Add(Sys(4.0, 100, EventLevel.Information, "Application", "Contoso.Inventory", "None", Ws,
            "Contoso Inventory finished the nightly catalog sync. 1,284 items, 0 errors."));

        drafts.Add(Sys(6.0, 100, EventLevel.Warning, "Application", "Contoso.Inventory", "None", Ws,
            "Contoso Inventory skipped 12 items because the supplier feed timed out."));
    }

    private static void AddFiller(List<Draft> drafts)
    {
        var rng = new Random(Seed);
        string[] computers =
        [
            "NW-DC01.northwind.local",
            "NW-FS02.northwind.local",
            "NW-WS-14.northwind.local",
            "NW-LAP-07.northwind.local"
        ];
        string[] users = ["j.harper", "m.okonkwo", "a.chen", "svc-backup"];

        for (var i = 0; i < 80; i++)
        {
            var hours = 18.0 + rng.NextDouble() * 140.0;
            var computer = computers[rng.Next(computers.Length)];
            var user = users[rng.Next(users.Length)];
            switch (rng.Next(5))
            {
                case 0:
                    drafts.Add(Sys(hours, 12, EventLevel.Information, "System", "Microsoft-Windows-Kernel-General", "None", computer,
                        "The operating system started at system time " + hours.ToString("0.00", System.Globalization.CultureInfo.InvariantCulture) + "."));
                    break;
                case 1:
                    drafts.Add(Sys(hours, 6013, EventLevel.Information, "System", "EventLog", "None", computer,
                        "The system uptime is " + (int)hours + " seconds."));
                    break;
                case 2:
                    drafts.Add(Sys(hours, 7040, EventLevel.Information, "System", "Service Control Manager", "None", computer,
                        "The start type of the Background Intelligent Transfer Service was changed from demand start to auto start."));
                    break;
                case 3:
                    drafts.Add(Sys(hours, 4624, EventLevel.LogAlways, "Security", "Microsoft-Windows-Security-Auditing", "Logon", "NW-DC01.northwind.local",
                        SuccessLogon(user, "3", "10.8.24." + rng.Next(20, 80), computer.Split('.')[0]),
                        Data(("TargetUserName", user), ("LogonType", "3"))));
                    break;
                default:
                    drafts.Add(Sys(hours, 4634, EventLevel.LogAlways, "Security", "Microsoft-Windows-Security-Auditing", "Logoff", "NW-DC01.northwind.local",
                        "An account was logged off.\r\n\r\nSubject:\r\n\tAccount Name:\t\t" + user + "\r\n\tAccount Domain:\t\tNORTHWIND",
                        Data(("TargetUserName", user))));
                    break;
            }
        }
    }

    private static Draft Sys(
        double hoursAgo,
        int id,
        EventLevel level,
        string log,
        string source,
        string task,
        string computer,
        string message,
        Dictionary<string, string>? data = null) => new()
    {
        HoursAgo = hoursAgo,
        Id = id,
        Level = level,
        Log = log,
        Source = source,
        Task = task,
        Computer = computer,
        Message = message,
        Data = data
    };

    private static Dictionary<string, string> Data(params (string Key, string Value)[] pairs)
    {
        var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var (key, value) in pairs)
            map[key] = value;
        return map;
    }

    private static string FailedLogon(string user, string workstation, string address, string logonType) =>
        "An account failed to log on.\r\n\r\n" +
        "Subject:\r\n\tSecurity ID:\t\tS-1-0-0\r\n\tAccount Name:\t\t-\r\n\tAccount Domain:\t\t-\r\n\tLogon ID:\t\t0x0\r\n\r\n" +
        "Logon Type:\t\t\t" + logonType + "\r\n\r\n" +
        "Account For Which Logon Failed:\r\n\tSecurity ID:\t\tS-1-0-0\r\n\tAccount Name:\t\t" + user + "\r\n\tAccount Domain:\t\tNORTHWIND\r\n\r\n" +
        "Failure Information:\r\n\tFailure Reason:\t\tUnknown user name or bad password.\r\n\tStatus:\t\t\t0xC000006D\r\n\tSub Status:\t\t0xC000006A\r\n\r\n" +
        "Network Information:\r\n\tWorkstation Name:\t" + workstation + "\r\n\tSource Network Address:\t" + address + "\r\n\tSource Port:\t\t51442";

    private static string SuccessLogon(string user, string logonType, string address, string workstation) =>
        "An account was successfully logged on.\r\n\r\n" +
        "Subject:\r\n\tAccount Name:\t\t-\r\n\tAccount Domain:\t\t-\r\n\r\n" +
        "Logon Information:\r\n\tLogon Type:\t\t" + logonType + "\r\n\r\n" +
        "New Logon:\r\n\tAccount Name:\t\t" + user + "\r\n\tAccount Domain:\t\tNORTHWIND\r\n\r\n" +
        "Network Information:\r\n\tWorkstation Name:\t" + workstation + "\r\n\tSource Network Address:\t" + address;

    private sealed class Draft
    {
        public double HoursAgo { get; init; }
        public int Id { get; init; }
        public EventLevel Level { get; init; }
        public string Log { get; init; } = "";
        public string Source { get; init; } = "";
        public string Task { get; init; } = "";
        public string Computer { get; init; } = "";
        public string Message { get; init; } = "";
        public Dictionary<string, string>? Data { get; init; }
    }
}

public sealed class DemoEventLogSource : IEventLogSource
{
    private readonly IReadOnlyList<EventRecord> _events;

    public DemoEventLogSource(DateTimeOffset now)
    {
        _events = DemoEventGenerator.Create(now);
    }

    public DemoEventLogSource(IReadOnlyList<EventRecord> events)
    {
        _events = events;
    }

    public IReadOnlyList<string> GetChannelNames(SessionRequest session, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        return DemoEventGenerator.Channels;
    }

    public EventReadResult Query(
        EventQuery query,
        SessionRequest session,
        IProgress<ReadProgress>? progress,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        QueryValidator.Validate(query);
        progress?.Report(new ReadProgress(0, query.Channels[0].LogName, "Reading demo events…"));
        var events = EventSearch.Execute(_events, query);
        progress?.Report(new ReadProgress(events.Count, null, $"Read {events.Count:N0} demo events"));
        return new EventReadResult { Events = events };
    }
}
