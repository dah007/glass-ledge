# Dial clock

An analog clock face in the Orbit 3a colours: 60 ticks (the 12 hour ticks longer and heavier), white hour
and minute hands that creep with the time, and a coral second hand with a short tail, ticking once a second.

There's no glass card: like [Clock](../clock) and [Orbit clock](../orbit-clock), `plugin.json` sets
`"chrome": "none"`. The face itself is a see-through night by default, with a soft shadow so the clock
reads over any wallpaper; pick **None** for the face to show just the ticks and hands. In Windows High
Contrast GlassLedge draws its card anyway and the clock follows the theme's colours.

## Using it

1. Open GlassLedge > **General** > **Allow plugins**.
2. **Add pane** > **Dial clock**.
3. Right-click > **Dial colors…** to pick a colour for the face, the ticks, the hour and minute hands and the second hand: click a part, then a swatch, or type a hex code (`#AARRGGBB` for see-through). The pane previews as you go; **Cancel** puts the old colours back. Each pane keeps its own colours, in `%APPDATA%\GlassLedge\plugin-data\dial-clock`.
4. Right-click > **Size** for Small (160 px), Medium (240 px, the default), Large (320 px) or Extra large (420 px).

## The files

| File | What it is |
| --- | --- |
| [`plugin.json`](plugin.json) | The manifest: id `dial-clock`, entry assembly and class, square `sizes`, `"chrome": "none"`. |
| [`DialClock.csproj`](DialClock.csproj) | The project, copied from `plugins/orbit-clock`. |
| [`DialClockPlugin.cs`](DialClockPlugin.cs) | The `IWidgetPlugin` entry point. |
| [`DialClockView.cs`](DialClockView.cs) | The pane: the face in a `Viewbox`, ticking once a second, and the **Dial colors…** menu item (`IWidgetMenu`). |
| [`DialFace.cs`](DialFace.cs) | The drawing: face, ticks and hands on a 160 x 160 canvas. |
| [`DialColors.cs`](DialColors.cs) | The four colours, hex reading and writing, and the per-pane store. |
| [`DialColorsWindow.cs`](DialColorsWindow.cs) | The colour window. |
