# Orbit clock

The time as three orbits around a coral core, taken from the Orbit icon: **seconds** on the outer ring,
**minutes** in the middle and **hours** (12-hour) inside. Each ring is a faint track with an arc from
12 o'clock to the current value and a dot riding the end of the arc; the core shows the time as text.

There's no card behind it: like [Clock](../clock), `plugin.json` sets `"chrome": "none"`, so the orbits
sit straight on the desktop with a soft shadow to stay readable over light wallpapers. In Windows High
Contrast GlassLedge draws its card anyway and the rings switch to the theme's colours.

## Using it

1. Open GlassLedge > **General** > **Allow plugins**.
2. **Add pane** > **Orbit clock**.
3. Right-click > **Orbit colors…** to pick a colour for the seconds, minutes and hours rings and the centre: click a part, then a swatch, or type a hex code (`#AARRGGBB` for see-through; **None** clears the centre). The pane previews as you go; **Cancel** puts the old colours back. Each pane keeps its own colours, in `%APPDATA%\GlassLedge\plugin-data\orbit-clock`.
4. Right-click > **Size** for Small (160 px), Medium (240 px, the default), Large (320 px) or Extra large (420 px).

## The files

| File | What it is |
| --- | --- |
| [`plugin.json`](plugin.json) | The manifest: id `orbit-clock`, entry assembly and class, square `sizes`, `"chrome": "none"`. |
| [`OrbitClock.csproj`](OrbitClock.csproj) | The project, copied from `plugins/clock`. |
| [`OrbitClockPlugin.cs`](OrbitClockPlugin.cs) | The `IWidgetPlugin` entry point. |
| [`OrbitClockView.cs`](OrbitClockView.cs) | The pane: the face in a `Viewbox`, ticking once a second, and the **Orbit colors…** menu item (`IWidgetMenu`). |
| [`OrbitFace.cs`](OrbitFace.cs) | The drawing: three orbits and the centre on a 160 x 160 canvas. |
| [`OrbitColors.cs`](OrbitColors.cs) | The four colours, hex reading and writing, and the per-pane store. |
| [`OrbitColorsWindow.cs`](OrbitColorsWindow.cs) | The colour window. |
