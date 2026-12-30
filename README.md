# EventScope

EventScope is a Windows desktop app for searching Windows Event Logs on this PC or a remote computer. Filter by time, level, event ID, provider, and keyword, then read the message, export the rows, or open a quick view for common problems such as failed logons, unexpected shutdowns, and service failures.

It is part of the Scope family, with FolderScope, NetScope, and ADScope.

**More apps:** [https://www.coreydblackwell.com/apps/](https://www.coreydblackwell.com/apps/)

Version 1.0.0. WinForms on .NET 8. The published build is a self-contained 64-bit executable. No installer.

![EventScope showing fictional demo events](EventScope.png)

## Requirements

- Windows 10 or Windows 11, 64-bit, to build and to run.
- [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0) to build and test.
- A published `EventScope.exe` includes the runtime, so the PC you copy it to does not need .NET installed.
- Reading the Security log requires an administrator. If Windows denies access, use **Restart as administrator** in the message banner.

## Build

From the repository root:

```text
dotnet test -c Release
dotnet publish src/EventScope.App/EventScope.App.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableWindowsTargeting=true -p:EnableCompressionInSingleFile=true
```

The executable is written to:

```text
src/EventScope.App/bin/Release/net8.0-windows/win-x64/publish/EventScope.exe
```

`dotnet test` runs the xUnit suite for query building, filtering, exports, and demo data. Those tests do not need the Windows Event Log service.

## Run

```text
EventScope.exe
EventScope.exe --demo
```

Double-click the executable, or start it from a command prompt. `--demo` fills the window with fictional events and does not read live logs.

Leave the computer name blank, or use `.`, `localhost`, or this PC's name, to read local logs. Any other name is a remote computer. EventScope uses the account that started it unless you turn on **Alternate credentials**. Passwords are not saved in filter presets.

If a remote query fails, remote event log access was blocked or the credentials were refused. On the target, allow the firewall rule **Remote Event Log Management**, confirm the computer is online, and use an account that can read its logs.

## What you can do

- Pick System, Application, Security, Setup, or any channel returned by the computer, and filter that list.
- Limit by time (last hour, 24 hours, 7 days, 30 days, a custom range, or any time), level, event ID, provider, and keyword.
- Event IDs accept commas, inclusive ranges, and exclusions: `4625, 7000-7034, -4634`.
- Queries are XPath executed by the event log service through `EventLogReader`, so filtering happens on the machine that owns the log.
- Results load off the UI thread, report progress, can be cancelled, and stop at the result limit. The grid pages through what was loaded. Column headers sort.
- Open a quick view for unexpected shutdowns, failed logons, account lockouts, service failures, disk and NTFS errors, Windows Update failures, application crashes, logon/logoff history, or RDP logons.
- Read the full message and XML, copy them, and open a web search for the event ID and source.
- Summarize the loaded events by level, source, and event ID, with the top errors listed separately.
- Export the loaded events to CSV or JSON.
- Save and load filter presets as JSON. Presets do not store passwords.

## Layout

- `src/EventScope.Core` — query building, in-memory filtering, XML, summaries, exports, presets, and demo data.
- `src/EventScope.App` — WinForms shell, Per-Monitor V2 DPI, and the Windows Event Log reader.
- `tests/EventScope.Tests` — xUnit tests for the core library.
- `EventScope.sln` — solution for the library, the app, and the tests.

## Limitations

- Keyword filtering uses the event log service's XPath `contains()` against the event XML. Wording that exists only inside a provider message DLL, and not in the event data, may not match. The grid still shows `FormatDescription` when Windows can render it.
- Information also matches Security audit events, which Windows stores as level 0.
- Event IDs are the 16-bit values stored in the log (0 through 65535).
- Alternate credentials are passed to `EventLogSession`. The password stays in the form and is not written into a preset or export.
- There is no live tail. A search reads up to the result limit, newest first within each selected log, then keeps the newest events across those logs.
- `--demo` never contacts the real event log service.

## Contributing

See [CONTRIBUTING.md](CONTRIBUTING.md) for how to report bugs, suggest features, and open pull requests. Please follow the [Code of Conduct](CODE_OF_CONDUCT.md).

## License

MIT, see [LICENSE](LICENSE).

