# How plugins work

> **Being rewritten for API version 2.** Plugins are now separate programs that talk to GlassLedge over GraphQL; this page still describes version 1 (a .dll loaded into GlassLedge) in places. [graphql-api.md](graphql-api.md) and [graphql-schema.graphql](graphql-schema.graphql) are the source of truth.

A fuller, host-vs-plugin flow diagram (lane by lane, from `plugin.json` on disk to a widget on screen) is on this whiteboard: <https://claude.ai/artifact/QmmiFR7Hc9Z6jYxQ3gWqno>.

```
GlassLedge.exe
 ├─ PluginManager ── finds ──▶ plugins\<id>\plugin.json   (beside the exe)
 │                           └▶ %APPDATA%\GlassLedge\plugins\<id>\plugin.json
 │      (only if Allow plugins is on)
 ├─ PluginLoader ── loads ───▶ <id>.dll in its own AssemblyLoadContext
 │                              └ shares GlassLedge.PluginApi with the app
 └─ PluginWidgetWindow ◀── CreateBody(context) ── IWidgetPlugin (the plugin)
      glass, colour, gloss, drag, menu               contents only
```

## The pieces

| Piece | Where | Job |
| --- | --- | --- |
| Contract | `src/GlassLedge.PluginApi` | `IWidgetPlugin`, `IWidgetContext`, `PluginTheme`, `PluginApiInfo`. The only thing a plugin references. |
| Manifest | `Core/Services/PluginManifestReader.cs` | Parses and validates `plugin.json`. Pure logic; unit-tested. |
| Discovery | `Core/Services/PluginDiscovery.cs` | Walks the two folders, reports problems, resolves duplicates. No plugin code runs. |
| Settings | `Core/Models/PluginWidgetSettings.cs`, `AppSettings.PluginWidgets` | Which plugin, where, colour, gloss, per widget. |
| Loader | `App/PluginLoader.cs` | One `AssemblyLoadContext` per plugin; hands `GlassLedge.PluginApi` back to the app's copy so types match. |
| Manager | `App/PluginManager.cs` | Starts/stops plugins when **Allow plugins** changes, adds and removes widgets, never lets a plugin crash the app. |
| Window | `App/PluginWidgetWindow.xaml(.cs)` | The glass: the same card, rim and sheen as a folder widget, with **Color…** and **Glossy**, drag, remembered position and the menu. |
| Context | `App/PluginWidgetContext.cs` | The app's side of `IWidgetContext`. |

## Why the host draws the glass

Every widget looks and behaves the same way (Windows theme, High Contrast, colour picking, glossy), and a plugin author can't get it wrong or forget it. The plugin writes a few controls.

## Why one shared copy of the API

If the plugin brought its own `GlassLedge.PluginApi.dll`, the app and the plugin would each load a copy, and .NET treats the two copies of `IWidgetPlugin` as different types: the cast fails. `PluginLoadContext` therefore never loads the API itself, and the plugin's project references it with `Private=false`.

## Load order and lifetime

1. Startup: discovery runs (reads manifests). If **Allow plugins** is on, saved plugin widgets are recreated.
2. Preferences OK with the switch changed: turning it on runs discovery again and starts plugins; turning it off stops them. Either way it happens immediately.
3. A widget is removed, or plugins are switched off: the window closes and the plugin's `Closed` event fires.
4. Assemblies stay loaded until the app exits (the load contexts aren't collectible), and their files stay locked, which is why updating a plugin needs a restart.

Discovery's problem list (`PluginManager.Problems`: why a folder was skipped) isn't shown anywhere in the app yet. Failures while a plugin *starts* are shown, as a tray notification.

## Not yet (planned, not built)

Install-from-URL and a gallery, single-file plugin packages, project templates and richer APIs (settings pages, per-widget saved data) are future phases.
