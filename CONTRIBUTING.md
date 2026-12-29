# Contributing to EventScope

Thanks for helping improve EventScope. Please follow the [Code of Conduct](CODE_OF_CONDUCT.md).

## Report a bug or suggest a feature

Open an issue on GitHub:

- Use the **Bug report** form for unexpected behavior. Include the EventScope version, Windows version, steps to reproduce, what you expected, what happened, and any logs or screenshots.
- Use the **Feature request** form for new capabilities or workflow changes.

Search existing issues first so the same report is not filed twice. Do not open a public issue for a security problem; see [SECURITY.md](SECURITY.md).

## Development workflow

1. Fork [loquetis/EventScope](https://github.com/loquetis/EventScope).
2. Clone your fork and create a branch from `main`.
3. Make your change.
4. Build and test (commands below).
5. Push the branch to your fork and open a pull request against `main`.
6. Fill in the pull request template: summary, related issue, type of change, and testing done.

Keep pull requests focused. Describe user-visible behavior when the change affects search, export, presets, or the WinForms UI.

## Build, run, and test

You need 64-bit Windows 10 or Windows 11 and the [.NET 8 SDK](https://dotnet.microsoft.com/download/dotnet/8.0). From the repository root:

```text
dotnet test -c Release
dotnet publish src/EventScope.App/EventScope.App.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true -p:IncludeNativeLibrariesForSelfExtract=true -p:EnableWindowsTargeting=true -p:EnableCompressionInSingleFile=true
```

`dotnet test` runs the xUnit suite for query building, filtering, exports, and demo data. Those tests do not need the Windows Event Log service.

The published executable is:

```text
src/EventScope.App/bin/Release/net8.0-windows/win-x64/publish/EventScope.exe
```

Run it with `EventScope.exe`, or `EventScope.exe --demo` to load fictional events without reading live logs. See [README.md](README.md) for requirements, remote-log notes, and limitations.

## Coding style

Match the existing C# in this repository:

- File-scoped namespaces, nullable reference types, and implicit usings (see `Directory.Build.props`).
- C# 12, as set in `Directory.Build.props`.
- Keep query building, filtering, XML, summaries, exports, presets, and demo data in `src/EventScope.Core`. Keep the WinForms shell and Windows Event Log reader in `src/EventScope.App`.
- Add or update xUnit tests in `tests/EventScope.Tests` when core behavior changes.
- Do not store passwords in filter presets or exports.

## Code of Conduct

This project follows the [Contributor Covenant Code of Conduct](CODE_OF_CONDUCT.md). By participating, you agree to uphold it.
