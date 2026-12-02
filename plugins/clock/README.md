# Clock

The time and date, in white text with no card behind it at all — the widget sits directly on the
desktop, the way a desktop icon's caption does. It drags, layers, removes and (in Windows High
Contrast) picks up the normal glass card exactly like any other plugin widget.

## Using it

1. Preferences > **Allow plugins** > OK.
2. Right-click a widget or the tray icon > **Add plugin widget** > **Clock**.
3. Drag it wherever you like. There is no **Color…** or **Glossy** choice — there's no card for
   either to change.
4. Right-click > **Size** for Small, Medium, Large or Extra large — the same choice folder widgets
   have. Medium is the default: a 120px clock face. The widget and its text resize together.

## Why no card

GlassLedge normally draws a tinted, bordered "glass" card around a plugin's contents. Clock's
`plugin.json` sets `"chrome": "none"`, which asks GlassLedge to skip that card outside Windows High
Contrast (which always wins, for accessibility — see [docs/plugins/manifest.md](../../docs/plugins/manifest.md)
and [docs/plugins/theming.md](../../docs/plugins/theming.md)). The host, not this plugin, decides what
colour the text gets in each case; `ClockView` just binds to `PluginTheme.Text`/`PluginTheme.SecondaryText`
like any other plugin would.

## The files

| File | What it is |
| --- | --- |
| [`plugin.json`](plugin.json) | The manifest: id `clock`, the entry assembly and class, the four `sizes` tiers, and `"chrome": "none"`. |
| [`Clock.csproj`](Clock.csproj) | The project, copied from `plugins/search-box`. |
| [`ClockPlugin.cs`](ClockPlugin.cs) | The entry point (`IWidgetPlugin`). One line: it returns the view. |
| [`ClockView.cs`](ClockView.cs) | The contents: two `TextBlock`s and a `DispatcherTimer`. |

## Changing it

All in [`ClockView.cs`](ClockView.cs):

- **Font sizes per Size tier** — `FontSizesFor(WidgetSize)`: Small 60/24, Medium 120/48 (the
  default), Large 160/64, Extra large 200/80 (time/date, in that order). Keep these in step with
  the box dimensions in [`plugin.json`](plugin.json)'s `sizes` if you change either.
- **How often it updates** — the timer's `Interval` (one minute).
- **Date/time format** — `now.ToString("t")` and `now.ToString("d")` in `Refresh()`; these follow
  the person's Windows locale and short-format settings.
- **The drop shadow** — the `DropShadowEffect`'s `BlurRadius`, `ShadowDepth` and `Opacity`. It's
  there so the text stays readable over a light wallpaper with no card behind it; don't remove it
  without checking that case.

## Tests

[`tests/GlassLedge.Plugins.Tests/ClockViewTests.cs`](../../tests/GlassLedge.Plugins.Tests/ClockViewTests.cs):
`Refresh()` shows the current time and date, the timer stops when the widget is closed, two widgets
keep independent timers and independent font sizes, the font-size table matches each tier, picking
a size up live (`SizeChanged`) updates the text, and the plugin's `CreateBody` returns a
`ClockView` — all against a fake context, so no app is needed.

```powershell
dotnet test tests/GlassLedge.Plugins.Tests
```
