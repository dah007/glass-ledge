# Development

[< Back to README.md](README.md)

## Requirements

- Windows 11 (22H2 or later)
- [.NET 10 SDK](https://dotnet.microsoft.com/download)
- [Inno Setup 6.3+](https://jrsoftware.org/isinfo.php) — only to build the installer
  (`winget install JRSoftware.InnoSetup`)

## Solution layout

| Project | Target | Purpose |
| --- | --- | --- |
| `src/GlassLedge.App` | `net10.0-windows` (WPF) | Widget windows, desktop pinning, glossy glass, wallpaper color sampling, shell icons, tray icon, color picker, About dialog, the plugin host (`PluginManager`) and the GraphQL plugin API server (`Api/`) |
| `src/GlassLedge.Core` | `net10.0` | Settings, widget sizes and layout, theme and adaptive glass palette, color math, folder listing, plugin manifest/sizes/menu/token rules and the .NET runtime check |
| `src/GlassLedge.PluginSdk` | `net10.0-windows` | For .NET plugins: the GraphQL client, `IWidgetSession`, `GlassWidgetWindow`, `PluginApp.Run`, `PluginTheme`. Plugins in other languages call the API directly. See [docs/plugins](docs/plugins/README.md) |
| `plugins/<name>` | `net10.0-windows` (WinExe) | One folder per plugin, each its own program (plugin API version 2). `search-box` is the reference example. Built and staged by the app build |
| `tests/GlassLedge.Tests` | `net10.0` (xUnit) | Unit tests for Core |
| `tests/GlassLedge.Plugins.Tests` | `net10.0-windows` (xUnit) | Tests for the plugins in `./plugins`, against a fake `IWidgetSession` |
| `tests/GlassLedge.AppTests` | `net10.0-windows` (xUnit) | Unit tests for App-layer logic: widget and brand themes (including accessibility), color presets, the color picker's areas, tile view models, and the plugin API end to end (real server, fake app, real SDK client) plus the schema snapshot |
| `tests/GlassLedge.TestSupport` | `net10.0` | Shared helpers for Smoke/E2E: launching an isolated app instance, locating the built exe |
| `tests/GlassLedge.Smoke` | `net10.0` (xUnit) | Launches the real built app; checks it starts/exits without crashing |
| `tests/GlassLedge.E2E` | `net10.0-windows` (xUnit, FlaUI) | Drives the real widget window and color picker via UI Automation |

A diagram of the above — the main program's object tree from `App.xaml.cs` down to its windows and managers, and the plugin lifecycle (host ⇄ plugin) laid out lane by lane — is kept on this whiteboard: <https://claude.ai/artifact/QmmiFR7Hc9Z6jYxQ3gWqno>.

## Build, test, run

```powershell
dotnet build
dotnet test --filter "Category!=Smoke&Category!=E2E"    # unit tests only (fast)
dotnet test tests\GlassLedge.Smoke         # launches the real app
dotnet test tests\GlassLedge.E2E           # drives the real app's UI
dotnet test                                             # everything
dotnet run --project src\GlassLedge.App
```

## Testing

Smoke and E2E tests launch the real `GlassLedge.exe` (the most recently built one
under `src\GlassLedge.App\bin`, or the path in `GLASSLEDGE_APP_EXE` if set), so build the
solution first. They need an interactive desktop session — they can't open windows from a
sandboxed or headless shell.

Each test gets its own isolated settings folder and single-instance mutex via two environment
variables the app honors only when set — `GLASSLEDGE_SETTINGS_DIR` (overrides where `settings.json` is
read/written) and `GLASSLEDGE_INSTANCE_ID` (suffixes the single-instance mutex name) — so tests never
touch your real `%APPDATA%\GlassLedge\settings.json` or collide with an instance of
the app you already have running. Both are no-ops for a normal launch.

E2E automates the widget window and color picker directly. Because widgets are desktop-owned
tool windows, the process never has a "main window" in the Win32 sense, and where UI Automation
places them in its tree varies by machine. So the tests find the app's windows with `EnumWindows`
(by process ID) and wrap each handle with UI Automation.
Driving the system tray's notification-area menu is intentionally out of scope (too
inconsistent across machines/CI runners to automate reliably), as is the native folder-picker
dialog used by "Add widget" and "Change folder".

## Continuous integration

`.github/workflows/ci.yml` runs on every push to `main` and every pull request, with three
parallel jobs on `windows-latest`: unit tests, smoke tests, and E2E tests. Each uploads its
TRX results as a build artifact. UI timing on shared runners varies, so the E2E step is retried
up to three times; a test that fails every time still fails the check.

## Building the installer

```powershell
.\build\build-installer.ps1                  # version from Directory.Build.props
.\build\build-installer.ps1 -Version 0.2.0   # override the version
.\build\build-installer.ps1 -SkipTests       # skip the test step
```

The script runs the Core unit tests (`tests\GlassLedge.Tests`, Release), publishes a framework-dependent `win-x64`
build to `artifacts\publish\win-x64`, then compiles `installer\GlassLedge.iss`.
Output: `artifacts\installer\GlassLedge-Setup-<version>.exe` (about 9 MB).

GlassLedge and its plugins don't carry .NET; they share the machine's **.NET Desktop Runtime** and **ASP.NET Core
Runtime** (the plugin API server is ASP.NET Core). The installer checks for both (any 10.x release, where the .NET
host looks: the registered install location and `Program Files\dotnet`). For each one missing, it lists it on the
Ready page, downloads Microsoft's installer from `https://aka.ms/dotnet/10.0/...` when you click Install, checks the
download has a valid Authenticode signature from Microsoft Corporation, and runs it (Windows asks for administrator
permission). If any step fails, Setup stops and says where to get .NET by hand. The .NET major version is the
`DotNetMajor` define in `installer\GlassLedge.iss`; change it together with the `TargetFramework`.

To test that logic without installing anything, compile with `/DRuntimeCheckOnly`: Setup checks and downloads as
normal, logs what it found, then stops before installing. Add `/DDotNetMajor=12` to see the missing-runtime path:

```powershell
& "$env:LOCALAPPDATA\Programs\Inno Setup 6\ISCC.exe" /DRuntimeCheckOnly /DDotNetMajor=12 /Fcheck installer\GlassLedge.iss
artifacts\installer\check.exe /VERYSILENT /LOG=check.log
```

Run without the installer, the framework-dependent `GlassLedge.exe` relies on the .NET host: if a runtime is missing it
shows a message with Microsoft's download link. Before starting a .NET plugin, GlassLedge reads the plugin's
`.runtimeconfig.json` and, if a runtime it needs is missing, shows a notification that downloads it when clicked.

The version lives in one place: `<Version>` in `Directory.Build.props`.

## Building the Microsoft Store package

`build\build-msix.ps1` builds the MSIX package for the Store (needs the Windows 10/11 SDK), using the identity in
`packaging\msix\store-identity.json`. The output is the unsigned package to upload; add `-TestSign` for a self-signed copy you
can install locally. (While the identity still holds placeholders, it builds only a self-signed `-DEV` package.) Unlike the installer,
the package is self-contained, because an MSIX package can't install .NET first; the bundled plugins still need the .NET Desktop
Runtime on the machine, and GlassLedge says so if it's missing. The manifest, logos and the step-by-step publishing
notes are in [`packaging/`](packaging/README.md). `MsixPackagingTests` checks the manifest template and logos on every test run.

## Releasing

Push a version tag and `.github/workflows/release.yml` builds the installer (stamped with the
tag's version) and attaches it to a GitHub Release with generated release notes:

```powershell
git tag v0.1.0
git push origin v0.1.0
```
