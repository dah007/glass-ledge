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
| `src/GlassLedge.App` | WPF | Windows, tray icon, drag/layering, color picker, plugin host (`PluginManager`, `PluginWidget`, `PluginWidgetMenu`) and the GraphQL plugin API server (`Api/`) |
| `src/GlassLedge.Core` | lib | Settings, models, widget layout/theme/color logic, plugin manifest/sizes/menu-merge/token rules — no WPF dependency, so it's the easiest place to unit test |
| `src/GlassLedge.PluginSdk` | WPF | For .NET plugins: the GraphQL client, `IWidgetSession`, `GlassWidgetWindow`, `PluginApp.Run`. Plugins in other languages call the API directly |
| `plugins/<name>` | WPF exe | One folder per plugin, each its own program; `search-box` is the reference example |
| `tests/GlassLedge.Tests` | xUnit | Core unit tests |
| `tests/GlassLedge.AppTests` | xUnit | App-layer unit tests (themes, color picker), plus the plugin API end to end (real server, fake app, real SDK client) and the schema snapshot |
| `tests/GlassLedge.Plugins.Tests` | xUnit | Plugin unit tests against a fake `IWidgetSession` |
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

## The plugin system (the part most likely to need care)

- **API version 2:** each plugin widget is a separate program (`executable` in plugin.json) that
  GlassLedge starts with a per-widget token, and that talks back over GraphQL (Hot Chocolate on
  Kestrel, 127.0.0.1 only). Version 1 (in-process .dll) is refused. Start with
  `docs/plugins/graphql-api.md`; the schema is `docs/plugins/graphql-schema.graphql`.
- `PluginDiscovery` only ever reads `plugin.json` files — it must never start a plugin program.
- Every resolver acts as the caller from the token (`PluginApiSchema.CallerKey`); no mutation takes a
  widget id. Keep it that way — it's what stops one plugin changing another's widget.
- `PluginApiServer.Check` (path, `Host`, no `Origin`, known token) runs before GraphQL. Don't loosen it.
- `registerWindow` must keep checking the window belongs to the widget's own process.
- Resolvers run off the UI thread; `PluginManager` moves every `IPluginApiHost` call onto the dispatcher.
- **Schema changes:** `PluginApiSchemaTests` fails until `docs/plugins/graphql-schema.graphql` matches.
  Regenerate with `GLASSLEDGE_UPDATE_SCHEMA=1` and keep the SDK's `ApiTypes.cs` in step.
- A broken plugin must never take the app down: launch failures, a program that never registers
  its window (20 s), and unexpected exits all end in a tray notification, never an exception.
- Hot Chocolate brings in `ChilliCream.Nitro.App` (its in-browser IDE, ~18 MB). The IDE is off, but
  its files can't be excluded: `GraphQLServerOptions`' constructor loads it (tried; the API tests fail).

## .NET runtime (installer vs. Store)

- The installer build is **framework-dependent** (`SelfContained=false` in the app's Release config).
  `installer/GlassLedge.iss` checks for the .NET Desktop and ASP.NET Core runtimes (`DotNetMajor`
  define) and downloads, signature-checks and installs any that are missing. Keep `DotNetMajor` in
  step with the `TargetFramework`. Test it with `ISCC /DRuntimeCheckOnly` (stops before installing).
- The MSIX build stays **self-contained** (`build/build-msix.ps1` passes `--self-contained true`):
  a Store package can't install .NET first.
- Bundled plugins are framework-dependent and use the machine's Desktop Runtime. Before starting
  any plugin, `PluginManager` uses `DotNetRuntimes.FirstMissingFor` (reads the plugin's
  `.runtimeconfig.json`) and, if a runtime is missing, shows a click-to-download notification
  instead of starting it. Don't make plugins self-contained (each would carry its own copy of .NET, tens of MB).

## Git / PR hygiene

- This repo uses PRs into `main` (see recent history — `release/x.y.z` and `fix/*` branches merged
  via PR). `.github/workflows/ci.yml` runs unit, smoke, and E2E jobs on every push/PR to `main`.
- The version lives in exactly one place: `<Version>` in `Directory.Build.props`. Releases are cut
  by pushing a `vX.Y.Z` tag (see "Releasing" in `DEVELOPMENT_GUIDE.md`) — don't hand-edit version
  numbers elsewhere.
