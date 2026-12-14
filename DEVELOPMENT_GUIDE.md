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
| `src/GlassLedge.App` | `net10.0-windows` (WPF) | Widget windows, desktop pinning, glossy glass, wallpaper color sampling, shell icons, tray icon, color picker, About dialog |
| `src/GlassLedge.Core` | `net10.0` | Settings, widget sizes and layout, theme and adaptive glass palette, color math, folder listing |
| `src/GlassLedge.PluginApi` | `net10.0-windows` | The plugin contract (`IWidgetPlugin`, `IWidgetContext`, `PluginTheme`). The only project a plugin references. See [docs/plugins](docs/plugins/README.md) |
| `plugins/<name>` | `net10.0-windows` | One folder per plugin. `search-box` is the reference example. Built and staged by the app build |
| `tests/GlassLedge.Tests` | `net10.0` (xUnit) | Unit tests for Core |
| `tests/GlassLedge.Plugins.Tests` | `net10.0-windows` (xUnit) | Tests for the plugins in `./plugins`, using a fake widget context |
| `tests/GlassLedge.AppTests` | `net10.0-windows` (xUnit) | Unit tests for App-layer logic: widget and brand themes (including accessibility), color presets, the color picker's areas, tile view models, and the plugin host |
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
dialog used by "Add pane > Folder…" and "Change folder".

## Retaking the screenshots

```powershell
.\build\take-screenshots.ps1
```

This builds the solution and runs `ScreenshotTests` (`tests/GlassLedge.E2E`, category `Screenshots`). It launches
the app on a sample desktop (four folder panes over sample folders, plus the Search box, Clock, Fill gauge
and Weather plugins), opens each menu and window, and saves the pictures to `screenshots/`, copying
the ones the website uses to `docs/assets/`.
It drives the real mouse and keyboard and presses Win+D first, so leave the PC alone while it runs. It uses a
throwaway settings folder, so your own panes aren't touched. The test does nothing unless `GLASSLEDGE_SCREENSHOTS=1`
(the script sets it), so CI and ordinary test runs pass straight through it. `installer-startup.png` isn't covered.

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

The script runs the Core unit tests (`tests\GlassLedge.Tests`, Release), publishes a self-contained `win-x64` build to
`artifacts\publish\win-x64`, then compiles `installer\GlassLedge.iss`.
Output: `artifacts\installer\GlassLedge-Setup-<version>.exe`.

The version lives in one place: `<Version>` in `Directory.Build.props`.

## Building the Microsoft Store package

`build\build-msix.ps1` builds the MSIX package for the Store (needs the Windows 10/11 SDK), using the identity in
`packaging\msix\store-identity.json`. The output is the unsigned package to upload; add `-TestSign` for a self-signed copy you
can install locally. (While the identity still holds placeholders, it builds only a self-signed `-DEV` package.) The manifest, logos and the step-by-step publishing
notes are in [`packaging/`](packaging/README.md). `MsixPackagingTests` checks the manifest template and logos on every test run.

## Releasing

Push a version tag and `.github/workflows/release.yml` builds the installer (stamped with the
tag's version) and attaches it to a GitHub Release with generated release notes:

```powershell
git tag v0.1.0
git push origin v0.1.0
```
