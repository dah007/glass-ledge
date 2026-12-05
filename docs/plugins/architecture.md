# How plugins work

A fuller, host-vs-plugin flow diagram (lane by lane, from `plugin.json` on disk to a widget on screen) is on this
whiteboard: <https://claude.ai/artifact/QmmiFR7Hc9Z6jYxQ3gWqno>.

```
GlassLedge.exe                                              Clock.exe (one copy per widget)
 ├─ PluginDiscovery ── reads ──▶ plugins\<id>\plugin.json      │
 │                              %APPDATA%\GlassLedge\plugins   │
 ├─ PluginManager                                              │
 │    ├ checks the .NET runtime it needs is installed          │
 │    ├ issues a token, starts the program ──── env vars ────▶ │ PluginApp.Run
 │    └ owns position, size, colour, layer, menu               │  ├ query me
 ├─ PluginApiServer (Kestrel, 127.0.0.1, random port)          │  ├ GlassWidgetWindow
 │    guard: path, Host, no Origin, known token                │  ├ mutation registerWindow(hwnd)
 │    GraphQL: queries, mutations ◀──── HTTP POST ──────────── │  └ subscription widgetEvents
 │    widgetEvents ───────────────────── WebSocket ──────────▶ │
 └─ DesktopAttachment: pins the registered window to the desktop layer
```

## The pieces

| Piece | Where | Job |
| --- | --- | --- |
| Manifest | `Core/Services/PluginManifestReader.cs` | Parses and validates `plugin.json`. Pure logic; unit-tested. |
| Discovery | `Core/Services/PluginDiscovery.cs` | Walks the two folders, reports problems, resolves duplicates. Never starts a program. |
| Sizes, menus, tokens | `Core/Services/PluginSizes.cs`, `WidgetMenuMerge.cs`, `PluginSessions.cs` | Size tiers, merging a plugin's menu items with GlassLedge's, and per-widget tokens. Pure logic; unit-tested. |
| Runtime check | `Core/Services/DotNetRuntimes.cs`, `App/DotNetInstall.cs` | Reads a plugin's `.runtimeconfig.json` and checks its .NET runtimes are installed before starting it. |
| Settings | `Core/Models/PluginWidgetSettings.cs`, `AppSettings.PluginWidgets` | Which plugin, where, colour, gloss, size, per widget. |
| API server | `App/Api/PluginApiServer.cs`, `PluginApiSchema.cs`, `ApiTypes.cs` | The GraphQL server (Hot Chocolate on Kestrel). Works out the caller from the token; every resolver acts as that widget. |
| Manager | `App/PluginManager.cs`, `PluginWidget.cs`, `PluginWidgetMenu.cs` | Starts and stops programs, answers the API on the UI thread, shows the right-click menu, keeps widgets in the stack. |
| SDK | `src/GlassLedge.PluginSdk` | For .NET plugins: the client, `IWidgetSession`, `GlassWidgetWindow`, `PluginApp.Run`. |

## Why separate programs

A plugin that crashes, hangs or leaks takes only itself down. Plugins can be written in any language that can make
an HTTP request and open a window. And a plugin can be updated without restarting GlassLedge: turn plugins off and on.

## Why GlassLedge still decides so much

Every widget should look and behave the same way (Windows theme, High Contrast, colour picking, glossy, layers,
Hide all), and a plugin author shouldn't be able to get it wrong. So GlassLedge works out the colours and sends them,
decides where the window goes, puts it on the desktop layer and orders it, and shows the right-click menu from its
own process. The plugin reports drags and draws its contents.

## Why the token decides who is calling

GlassLedge makes a new random token for each widget when it starts the program, and forgets it when the program
stops. Every request carries it, and no mutation takes a widget id, so a plugin can only ever change its own widget.
`registerWindow` also checks the window belongs to that widget's process.

## Lifetime

1. Startup: discovery runs (reads manifests). If **Allow plugins** is on, the API server starts and each saved plugin
   widget's program is started.
2. The program connects, registers its window within 20 seconds, and subscribes to `widgetEvents`.
3. Preferences OK with the switch changed: turning it on runs discovery again and starts programs; turning it off
   stops them. Either way, immediately.
4. A widget is removed, plugins are switched off, or GlassLedge exits: GlassLedge sends `CLOSING`, waits 2 seconds,
   then stops the program if it is still running. If GlassLedge itself dies, the subscription ends and the programs
   exit on their own.
5. A program that exits unexpectedly, or never registers a window, produces a tray notification. The widget keeps its
   settings and comes back next time.

Discovery's problem list (`PluginManager.Problems`: why a folder was skipped) isn't shown anywhere in the app yet.

## Not yet (planned, not built)

Install-from-URL and a gallery, single-file plugin packages, project templates, settings pages and per-widget saved
data are future phases.
