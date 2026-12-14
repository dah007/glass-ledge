# Plugin API reference

Everything a plugin compiles against is in the `GlassLedge.PluginApi` project (`src/GlassLedge.PluginApi`). It is small on purpose. The code has full XML documentation, shown by your editor; this page is the overview.

Reference it **without copying it**, so the app and the plugin share one copy of every type:

```xml
<ProjectReference Include="..\..\src\GlassLedge.PluginApi\GlassLedge.PluginApi.csproj">
  <Private>false</Private>
</ProjectReference>
```

## `IWidgetPlugin`

```csharp
public interface IWidgetPlugin
{
    FrameworkElement CreateBody(IWidgetContext context);
}
```

The class `entryType` names implements this and needs a public parameterless constructor. GlassLedge makes **one instance** per plugin and calls `CreateBody` **once for each pane** the person adds, on the UI thread. Return any WPF element. It is sized to the manifest's `size` and placed inside the glass.

## `IWidgetContext`

What one pane may ask of GlassLedge.

| Member | Meaning |
| --- | --- |
| `string PluginId` | The id from `plugin.json`. |
| `Guid WidgetId` | Identifies this pane; stable across restarts. Use it to key per-pane data. |
| `WidgetSize? Size` | The pane's current size tier, or `null` if `plugin.json` has no `sizes` field. A plugin that doesn't declare `sizes` never needs to read this. |
| `bool TryOpenUri(Uri uri)` | Opens a **web address** (`http` or `https` only) in the default browser. Returns false for any other kind of address or if the browser can't start. Use it instead of starting a process yourself. |
| `event EventHandler? Closed` | Raised when the pane is removed or plugins are switched off. Stop timers and unsubscribe from events here. |
| `event EventHandler? SizeChanged` | Raised when the person picks a different size from the right-click **Size** menu. Re-read `Size` when it fires. A plugin that doesn't declare `sizes` never sees this fire. |
| `string? PreviousPluginId` | The id of the plugin this pane belonged to before GlassLedge moved it here because that plugin was merged into yours (for example `orbit-clock` for a pane that is now a Clock), or `null`. Use it on first load to give a moved pane its old look. Has a default, so it is optional to implement. |

## `IWidgetMenu` (optional)

Implement it on the element `CreateBody` returns to add your own items to the top of the pane's right-click menu. `CreateMenuItems()` is called every time the menu opens; return new `MenuItem`s each time and handle their `Click` yourself. GlassLedge puts a separator under them, above its own items. If it throws, the menu opens without your items. See the [Clock plugin](../../plugins/clock), whose **Clock settings…** item opens its own settings window.

## `PluginTheme`

Constants naming the colours the glass provides, and `Bind(element, property, key)`. See [theming.md](theming.md).

## `PluginApiInfo`

`PluginApiInfo.Version` (currently `1`): the contract's version. See [manifest.md](manifest.md#versioning-the-contract).

## What the plugin does not get

The glass window, its colour and gloss, dragging, the saved position, the right-click menu (apart from your own items, through `IWidgetMenu`) and keyboard hand-over are all handled by GlassLedge. Plugins don't draw their own window or reach the window object. (Plugins *are* ordinary .NET code and can call any .NET API, which is why they are [trusted code](security.md).)

## Behaviour to know about

- **Keyboard focus.** Panes sit on the desktop layer and don't take focus. Clicking a text box in a plugin makes its window take keyboard focus until the person presses **Esc** (focus goes back to the previous window) or clicks elsewhere. Other controls (buttons) work with the mouse without taking focus; the tray's **Go to pane** moves keyboard focus to the first control.
- **Dragging.** A click that lands on a `Control` belongs to the plugin; a click on anything else (text, panels, the glass) drags the pane.
- **Failures.** Exceptions from the plugin's constructor or `CreateBody` are caught; the person sees a tray notification and the pane is skipped.
