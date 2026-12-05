# The .NET plugin SDK

`GlassLedge.PluginSdk` (`src/GlassLedge.PluginSdk`) is for plugins written in .NET with WPF. It does the GraphQL
talking described in [graphql-api.md](graphql-api.md) and gives the widget GlassLedge's glass window, so a plugin
only writes its contents. The code has full XML documentation, shown by your editor; this page is the overview.

A plugin in another language doesn't need it: it calls the same API directly. Everything the SDK does is an API
call anyone can make.

Reference it like any library; it is copied beside your `.exe`:

```xml
<ProjectReference Include="..\..\src\GlassLedge.PluginSdk\GlassLedge.PluginSdk.csproj" />
```

## `PluginApp.Run`

```csharp
[STAThread]
private static int Main() => PluginApp.Run(session => new MyView(session));
```

The whole of a plugin's `Main`. It reads the address and token GlassLedge put in the environment, connects, opens a
`GlassWidgetWindow`, calls your function **once** to build the contents (on the UI thread), and runs until
GlassLedge closes the widget. GlassLedge starts a separate copy of the program for every widget, so one call is one
widget.

| Exit code | Meaning |
| --- | --- |
| `0` | GlassLedge closed the widget normally. |
| `PluginApp.ExitNotStartedByGlassLedge` (2) | Someone ran the `.exe` by hand. It shows a message saying how to add the widget instead. |
| `PluginApp.ExitCouldNotConnect` (3) | GlassLedge couldn't be reached, or refused the token. The reason goes to standard error. |

## `IWidgetSession`

What one widget may ask of GlassLedge. Events arrive on the UI thread.

| Member | Meaning |
| --- | --- |
| `string PluginId` | The id from `plugin.json`. |
| `Guid WidgetId` | Identifies this widget; stable across restarts. Use it to key per-widget data. |
| `WidgetSize? Size` | The widget's size tier, or `null` if `plugin.json` has no `sizes`. |
| `Task<bool> OpenUriAsync(Uri)` | Asks GlassLedge to open a **web address** (`http` or `https` only) in the default browser. False for anything else, or if the browser can't start. |
| `Task<IReadOnlyList<MenuItem>> MergeMenuAsync(items, includeDefault)` | Sets the widget's own right-click items (the API's `mergeMenu`). With `includeDefault: true` they come first, then GlassLedge's menu. Returns the merged menu. An empty list goes back to GlassLedge's menu alone. |
| `GlassLedgeClient? Client` | The raw GraphQL client, for anything else in the API (`position`, `widgets`, `theme`, `invokeMenuItem`…). Null in tests. |
| `event Closed` | The widget was removed, plugins were turned off, or GlassLedge is exiting. Stop timers and release things; the program exits straight after. |
| `event SizeChanged` | The person picked a size from the **Size** menu. Re-read `Size`. |
| `event MenuItemClicked` | The person chose one of your own menu items; `e.Id` is the id you gave it. |

## `MenuItemInput`

One item for `MergeMenuAsync`: `Id`, `Label`, and optionally `Enabled`, `Checked` (shows a tick), `ToolTip`,
`IsSeparator` and `Children` (one level of submenu). The rules (unique ids, lengths, at most 40 items) are in
[graphql-api.md](graphql-api.md#the-four-base-operations).

```csharp
await session.MergeMenuAsync([new MenuItemInput("refresh", "Refresh now")], includeDefault: true);
session.MenuItemClicked += (_, e) => { if (e.Id == "refresh") Refresh(); };
```

## `GlassLedgeClient`

`ExecuteAsync(query, variables)` for any query or mutation, `ExecuteAsync<T>(query, field, variables)` to read one
field into a type from `ApiTypes.cs`, and `SubscribeAsync` for `widgetEvents`. Errors from GlassLedge (a refused
request, say) throw `GlassLedgeApiException` with GlassLedge's message.

```csharp
var where = await session.Client!.ExecuteAsync<WidgetPosition>("{ position { x y } }", "position");
```

## `PluginTheme`

Constants naming the colours the glass provides, and `Bind(element, property, key)`. See [theming.md](theming.md).

## `PluginApiInfo`

`PluginApiInfo.Version` (`2`): the API version this SDK speaks, the same number that goes in `plugin.json`. It also
names the environment variables GlassLedge sets (`GLASSLEDGE_API_URL`, `GLASSLEDGE_TOKEN`, `GLASSLEDGE_WIDGET_ID`,
`GLASSLEDGE_PLUGIN_ID`).

## What the window does for you

`GlassWidgetWindow` is a normal WPF window, in your process, that follows GlassLedge's lead:

- **Glass.** The tinted card, rim and gloss, in the colours GlassLedge sends, or no card at all for a
  `chrome: "none"` plugin (except in High Contrast). It repaints on every theme change.
- **Position and size.** It opens where GlassLedge says, at the size GlassLedge says, and moves or resizes when told.
- **Dragging.** A click that lands on a `Control` belongs to your contents; a click anywhere else drags the widget.
  When the drag ends it reports the move, and GlassLedge saves it (and pulls it back on screen if needed).
- **Right-click.** Shows GlassLedge's menu, with your items merged in.
- **Keyboard focus.** Widgets sit on the desktop layer and don't take focus. Clicking a text box takes keyboard focus
  until the person presses **Esc** (focus goes back to the window they were in) or clicks elsewhere. The tray's
  **Go to widget** moves focus to your first control.
- **Hide all / Show all** and closing are handled too.

## Failures

A plugin can't take GlassLedge down: it is a separate process. If your program fails to start, doesn't register its
window within 20 seconds, or exits without being asked, GlassLedge shows a tray notification. The widget keeps its
settings and comes back the next time plugins start.
