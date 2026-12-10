# CLAUDE.md

Guidance for Claude Code (and other agents) working in this repository.

## What this is

GlassLedge: a Windows 11 desktop app (WPF, `net10.0-windows`) that pins glossy "glass" widgets
to the desktop layer — folder widgets, plus plugin widgets (Search box, Clock) that third-party
code can add. See [README.md](README.md) for the product pitch and [DEVELOPMENT_GUIDE.md](DEVELOPMENT_GUIDE.md)
for the full build/test/release workflow; this file only covers what an agent needs to work safely
and quickly.

A visual map of the main program's object tree and the plugin host/plugin lifecycle is kept on
this whiteboard: <https://claude.ai/artifact/QmmiFR7Hc9Z6jYxQ3gWqno>.

## Solution layout

| Project | Target | Purpose |
| --- | --- | --- |
| `src/GlassLedge.App` | WPF | Windows, tray icon, drag/layering, color picker, plugin host (`PluginManager`, `PluginLoader`, `PluginWidgetWindow`) |
| `src/GlassLedge.Core` | lib | Settings, models, widget layout/theme/color logic — no WPF dependency, so it's the easiest place to unit test |
| `src/GlassLedge.PluginApi` | WPF | The plugin contract (`IWidgetPlugin`, `IWidgetContext`). The *only* project a plugin references |
| `plugins/<name>` | WPF | One folder per plugin; `search-box` is the reference example |
| `tests/GlassLedge.Tests` | xUnit | Core unit tests |
| `tests/GlassLedge.AppTests` | xUnit | App-layer unit tests (themes, color picker, plugin host) |
| `tests/GlassLedge.Plugins.Tests` | xUnit | Plugin unit tests against a fake `IWidgetContext` |
| `tests/GlassLedge.Smoke`, `tests/GlassLedge.E2E` | xUnit | Launch/drive the real built app — need an interactive desktop, see below |

## Build, test, run

```powershell
dotnet build
dotnet test --filter "Category!=Smoke&Category!=E2E"    # unit tests only — fast, run this by default
dotnet test tests\GlassLedge.Smoke                       # launches the real app
dotnet test tests\GlassLedge.E2E                         # drives the real app's UI
dotnet run --project src\GlassLedge.App
```

- **Default to the filtered unit-test command above** when verifying a change. Smoke and E2E
  tests launch the real `GlassLedge.exe`, need an interactive desktop session, and will not run
  headless — don't try to force them in a sandboxed shell.
- Smoke/E2E tests honor `GLASSLEDGE_SETTINGS_DIR` and `GLASSLEDGE_INSTANCE_ID` so they never touch
  a real `%APPDATA%\GlassLedge\settings.json` or collide with an already-running instance.
- Smoke and E2E tests are marked `[Trait("Category", "Smoke"|"E2E")]`; that's what the filter above excludes.

## Code conventions already in this codebase

Match these — don't introduce a different style in new code:

- **File-scoped namespaces** (`namespace GlassLedge.App;`), enforced by `.editorconfig` (warning).
- **Nullable reference types and implicit usings are on everywhere** (`Directory.Build.props`).
- Internal visibility by default; `sealed` on concrete classes that aren't designed for inheritance.
- **Primary constructors** are used for simple dependency injection, e.g. `internal sealed class PluginManager(App app)`.
- **XML doc comments (`/// <summary>`) are the norm here**, including on `internal` members — this
  project documents the *why* and the non-obvious contract on most types and public members, more
  heavily than a typical "comment only when non-obvious" codebase. Follow that existing density in
  files that already have it; don't strip it out.
- 4-space indent for C#, 2-space for csproj/xaml/json/yml (`.editorconfig`).

## Naming: "pane" in the UI, "widget" in code

- Everything people see says **pane**: menus ("Add pane", "Remove pane", "Go to pane"), the manager window's
  Panes page, dialogs, notifications, docs. A folder pane shows a folder; a plugin pane shows a plugin.
- Code keeps **widget**: `FolderWindow`, `WidgetPalette`, `WidgetSize`, `AddWidget()`, and above all the plugin
  API (`IWidgetPlugin`, `IWidgetContext`, `PluginTheme` keys), which third-party plugins build against. Don't
  rename those.
- The in-app folder browser is the **folder view** ("Open folders in GlassLedge"), so "pane" only ever means a
  pane on the desktop. `PaneWindow` is the folder view's class name and stays as it is.

## The plugin system (the part most likely to need care)

- `PluginDiscovery` only ever reads `plugin.json` files — it must never execute plugin code.
- `PluginLoader` gives each plugin its own `AssemblyLoadContext`, but deliberately never loads a
  second copy of `GlassLedge.PluginApi` — the host and plugin must share one copy of that assembly
  or type casts (`IWidgetPlugin`) fail across the load-context boundary. See
  `PluginLoadContext.Load` in `src/GlassLedge.App/PluginLoader.cs` before touching this.
- `IWidgetContext` (`src/GlassLedge.PluginApi/IWidgetContext.cs`) is the entire API surface a
  plugin gets. Keep it small and deliberate — it's documented as a security boundary in
  `docs/plugins/security.md`, since plugins are otherwise trusted, in-process code.
- A broken plugin must never take the app down: `PluginManager.Create` wraps plugin construction
  in try/catch and reports a tray notification instead of throwing.
- Full plugin architecture docs live in `docs/plugins/` (`architecture.md`, `manifest.md`,
  `security.md`, `api.md`).

## Git / PR hygiene

- This repo uses PRs into `main` (see recent history — `release/x.y.z` and `fix/*` branches merged
  via PR). `.github/workflows/ci.yml` runs unit, smoke, and E2E jobs on every push/PR to `main`.
- The version lives in exactly one place: `<Version>` in `Directory.Build.props`. Releases are cut
  by pushing a `vX.Y.Z` tag (see "Releasing" in `DEVELOPMENT_GUIDE.md`) — don't hand-edit version
  numbers elsewhere.
