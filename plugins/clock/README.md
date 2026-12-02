# Clock

The time and date, in white text with no card behind it at all — the widget sits directly on the
desktop, the way a desktop icon's caption does. It drags, layers, removes and (in Windows High
Contrast) picks up the normal glass card exactly like any other plugin widget.

## Using it

1. Preferences > **Allow plugins** > OK.
2. Right-click a widget or the tray icon > **Add plugin widget** > **Clock**.
3. Drag it wherever you like. There is no **Color…** or **Glossy** choice — there's no card for
   either to change.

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
| [`plugin.json`](plugin.json) | The manifest: id `clock`, the entry assembly and class, contents size (220 x 70), and `"chrome": "none"`. |
| [`Clock.csproj`](Clock.csproj) | The project, copied from `plugins/search-box`. |
| [`ClockPlugin.cs`](ClockPlugin.cs) | The entry point (`IWidgetPlugin`). One line: it returns the view. |
| [`ClockView.cs`](ClockView.cs) | The contents: two `TextBlock`s and a `DispatcherTimer`. |

## Changing it

All in [`ClockView.cs`](ClockView.cs):

- **Font sizes** — the `FontSize` on `TimeText` (24) and `DateText` (14).
- **How often it updates** — the timer's `Interval` (one minute).
- **Date/time format** — `now.ToString("t")` and `now.ToString("d")` in `Refresh()`; these follow
  the person's Windows locale and short-format settings.
- **The drop shadow** — the `DropShadowEffect`'s `BlurRadius`, `ShadowDepth` and `Opacity`. It's
  there so the text stays readable over a light wallpaper with no card behind it; don't remove it
  without checking that case.

## Tests

[`tests/GlassLedge.Plugins.Tests/ClockViewTests.cs`](../../tests/GlassLedge.Plugins.Tests/ClockViewTests.cs):
`Refresh()` shows the current time and date, the timer stops when the widget is closed, two widgets
keep independent timers, and the plugin's `CreateBody` returns a `ClockView` — all against a fake
context, so no app is needed.

```powershell
dotnet test tests/GlassLedge.Plugins.Tests
```
