# Clock

One clock, four faces, on a transparent background in the Orbit 3a colours:

| Face | What it shows |
| --- | --- |
| **Digital** | The time as text, seconds in the accent colour, AM/PM and the date under it. |
| **Orbit** | Seconds, minutes and hours as three rings around a centre showing the time. |
| **Dial** | An analog face: 60 ticks, creeping hour and minute hands, a second hand with a short tail. |
| **Fill** | A round glass that fills with the day, midnight to midnight, with the time in it. |

There's no glass card behind it: `plugin.json` sets `"chrome": "none"`, and a soft shadow keeps the clock
readable over light wallpaper. In Windows High Contrast GlassLedge draws its card anyway (see
[docs/plugins/manifest.md](../../docs/plugins/manifest.md)) and the clock follows the theme's colours.

## Using it

1. Right-click a pane or the tray icon > **Options** > **General** > **Allow plugins**.
2. **Add pane** > **Clock**. A new pane starts on Digital, showing the date.
3. Right-click > **Clock type** to switch face (Digital, Orbit, Dial or Fill) on the spot; it's saved as soon
   as you pick it.
4. Right-click > **Clock settings…**:
   - **Face**: Digital, Orbit, Dial or Fill.
   - **Caption**: a short line under the clock, such as "Kitchen" or "Tokyo office". Empty for none.
   - **Time**: the Windows setting, 12-hour or 24-hour. **Show seconds** and **Show date** work on every face.
   - **Colors**: start from a theme (Orbit 3a), then change any of the four parts: **Background** (the dial
     face, the fill glass, behind the orbits), **Hands and rings**, **Seconds and accent**, and **Text**.
     Click a part, then a swatch, or type a hex code (`#AARRGGBB` for see-through; **None** clears it).
   The pane previews every change; **Cancel** puts the old settings back; **Reset** returns to Digital in Orbit 3a.
5. Right-click > **Size** for Small (160 px), Medium (240 px, the default), Large (320 px) or Extra large (420 px).
   The clock is square at every size.

Each pane keeps its own settings, in `%APPDATA%\GlassLedge\plugin-data\clock`.

## Coming from Orbit clock or Dial clock

Those two plugins were merged into this one. GlassLedge moves their panes over when it starts
(`RenamedPlugins` in GlassLedge.Core), and Clock gives each moved pane its old face, with seconds on, and its
old colours if it had saved any.

## The files

| File | What it is |
| --- | --- |
| [`plugin.json`](plugin.json) | The manifest: id `clock`, entry assembly and class, square `sizes`, `"chrome": "none"`. |
| [`Clock.csproj`](Clock.csproj) | The project, copied from `plugins/search-box`. |
| [`ClockPlugin.cs`](ClockPlugin.cs) | The `IWidgetPlugin` entry point. |
| [`ClockView.cs`](ClockView.cs) | The pane: ticking on every second, and the **Clock type** and **Clock settings…** menu items (`IWidgetMenu`). |
| [`ClockDisplay.cs`](ClockDisplay.cs) | The face, the date line and the caption on a 160 x 160 square. |
| [`ClockFaces.cs`](ClockFaces.cs) | The four faces. |
| [`ClockSettings.cs`](ClockSettings.cs) | The settings, the colours and themes, time formatting, and the per-pane store (with the import from the old plugins). |
| [`ClockSettingsWindow.cs`](ClockSettingsWindow.cs) | The settings window. |
