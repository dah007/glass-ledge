# The GlassLedge plugin API (GraphQL, API version 2)

A GlassLedge plugin is its own program. GlassLedge starts one copy of it for each widget, and the program talks
back to GlassLedge over a GraphQL API: it asks for its position, size, colours and menu, and gets told when
any of them change. The full schema is in [graphql-schema.graphql](graphql-schema.graphql). That file is
generated from the code and checked by a test, so it always matches what GlassLedge serves.

> This replaces the version 1 API, where a plugin was a .dll loaded into GlassLedge's own process. Version 1
> plugins are refused with a message asking for an update.

## How a widget's program starts

1. The person adds a plugin widget (or GlassLedge restores one at startup, when **Allow plugins** is on).
   For a .NET program, GlassLedge first reads its `<executable>.runtimeconfig.json` and checks the runtimes it
   names are installed; if one is missing, it says which in a notification (click to download) instead of
   starting the program.
2. GlassLedge makes a new secret token for that widget and starts the plugin's `executable` from plugin.json,
   with these environment variables:

   | Variable | Example |
   | --- | --- |
   | `GLASSLEDGE_API_URL` | `http://127.0.0.1:51234/graphql` (the port changes every time) |
   | `GLASSLEDGE_TOKEN` | `glp_` followed by 64 hex digits |
   | `GLASSLEDGE_WIDGET_ID` | the widget's id, stable across restarts |
   | `GLASSLEDGE_PLUGIN_ID` | the plugin's `id` |

3. The program asks for `me` (its position, sizes, theme and visibility), creates its window there, and calls
   `registerWindow` with the window handle. From then on GlassLedge keeps the window on the desktop layer, out
   of the taskbar and Alt+Tab, and in order with the other widgets.
4. The program subscribes to `widgetEvents` and reacts to them until it gets `CLOSING`, or until the
   subscription ends (GlassLedge has exited). Either way it exits.

If the program hasn't registered a window within 20 seconds, GlassLedge stops it. If it exits without being
asked to, the person gets a notification. The widget keeps its settings, so it comes back next time plugins start.

For .NET plugins, [`GlassLedge.PluginSdk`](../../src/GlassLedge.PluginSdk) does all of this. A plugin's whole
`Main` is one line, `PluginApp.Run(session => new MyView(session))`. See [plugins/clock](../../plugins/clock)
and [plugins/search-box](../../plugins/search-box).

## Calling it

- **Queries and mutations:** `POST` to `GLASSLEDGE_API_URL` with `{"query": "...", "variables": {...}}` and the
  header `Authorization: Bearer <GLASSLEDGE_TOKEN>`.
- **Subscriptions:** a WebSocket to the same address (`ws://`), subprotocol `graphql-transport-ws`, with the same
  `Authorization` header on the upgrade request.

Every field acts **as the calling widget**: the token decides who is calling, and no mutation takes a widget
id. A plugin can therefore only change its own widget. It can read where other widgets are (`widgets`,
`position(widgetId:)`).

## The four base operations

| Operation | GraphQL | What it does |
| --- | --- | --- |
| Get-Menu | `query { menu { … } }` | GlassLedge's default right-click menu for this widget, as a tree: `id`, `label`, `enabled`, `checked`, `isSeparator`, `source`, `toolTip`, `children`. Run any item with `mutation { invokeMenuItem(id: "…") }`. |
| Get-Sizes | `query { sizes { … } }` | All four tiers (`SMALL` to `EXTRA_LARGE`) with their contents size: GlassLedge's defaults, replaced tier by tier by the plugin's own `sizes` in plugin.json. Also `resizable`, the `current` tier and `currentSize`. |
| Get-Position | `query { position(widgetId: UUID) { x y } }` | Where a widget is, in device-independent pixels. Leave `widgetId` out for this widget; pass another widget's id (from `widgets`) to read that one. |
| Merge-Menu | `mutation { mergeMenu(items: […], includeDefault: true) { … } }` | Sets the widget's own menu items. With `includeDefault: true` they come first, then a separator and GlassLedge's menu; with `false` only the plugin's items show. Choosing one sends a `MENU_ITEM_CLICKED` event with its id. An empty list goes back to GlassLedge's menu alone. Returns the merged menu. |

Rules for `mergeMenu` items (a request that breaks any of them is refused, with every problem listed):
each needs an `id` (at most 64 characters, unique, not `separator` and not one of GlassLedge's own ids such
as `color` or `layer.toFront`) and a `label` (at most 80 characters). Submenus go one level deep, and there
are at most 40 items in all.

### GlassLedge's default menu ids

`color`, `glossy` (only for widgets with a card), `size` with `size.small`, `size.medium`, `size.large`,
`size.extraLarge` (only for resizable plugins), `layer` with `layer.toFront`, `layer.forward`,
`layer.backward`, `layer.toBack`, `layer.alwaysOnTop`, `remove`, `addWidget`, `addPluginWidget` with
`addPluginWidget.<plugin id>`, `preferences`, `about`, `exit`.

## Everything else

| Field | Kind | Purpose |
| --- | --- | --- |
| `apiVersion` | query | `2`. The same number goes in plugin.json. |
| `me` | query | Everything about this widget at once, including its merged `menu`. |
| `theme` | query | The glass colours as `#AARRGGBB`, plus `glossy`, `card` and `highContrast`. They already account for light/dark, High Contrast, Windows transparency, the wallpaper and the colour the person picked. |
| `widgets` | query | Every widget, folder and plugin, front to back: id, kind, plugin id, position, size, always on top. |
| `registerWindow(hwnd)` | mutation | Hands GlassLedge the window. Refused unless the window belongs to the calling program. |
| `reportMove(x, y)` | mutation | After the person drags the widget. GlassLedge keeps it on screen, saves it, and returns where it really is. Move the window there. |
| `openMenu` | mutation | Shows the merged menu at the mouse pointer. Call `AllowSetForegroundWindow(ASFW_ANY)` first, so GlassLedge's menu can take focus. |
| `openUri(uri)` | mutation | Opens an http or https address in the default browser. |
| `restack` | mutation | Puts every widget back in order. Call it after showing the window, or after it stops taking keyboard focus. |
| `widgetEvents` | subscription | `THEME_CHANGED`, `SIZE_CHANGED`, `POSITION_CHANGED`, `VISIBILITY_CHANGED` (Hide all / Show all), `MENU_ITEM_CLICKED`, `FOCUS_REQUESTED` (the tray's Go to widget), `CLOSING`. |

## Who decides what

| GlassLedge decides | The plugin decides |
| --- | --- |
| Where the widget is (the plugin reports drags, GlassLedge saves and corrects them) | Everything drawn inside the widget |
| Its size tier, and when to show or hide it | When to take keyboard focus (only while someone types) |
| Its colours, the gloss, and whether there is a card | Its own menu items, and what they do |
| The right-click menu (shown by GlassLedge, from GlassLedge's process) | |
| Front-to-back order, the desktop layer, Always on top | |

## Security

- The server listens on `127.0.0.1` only, on a port Windows picks.
- Every request needs a widget's token. Tokens are random (256 bits), new each time a program starts, and
  forgotten when it stops.
- Requests that come from a browser are refused: those carrying an `Origin` header, and those whose `Host`
  isn't `127.0.0.1` or `localhost` (DNS rebinding).
- The GraphQL IDE is turned off.
- A plugin is still a program running as the person, with everything that allows. The API doesn't sandbox
  it. What the API does guarantee is that a plugin can't use GlassLedge to change another widget, and can't
  register a window that isn't its own. Only add plugins you trust; see [security.md](security.md).
