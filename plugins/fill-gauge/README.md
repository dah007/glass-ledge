# Fill gauge

A round glass that fills from the bottom with a softly waved liquid, in the Orbit 3a colours. Right-click to
choose what it shows:

- **CPU**: use across all cores, from Windows' own counters (no extra software, no admin rights).
- **Memory**: physical memory in use.
- **Temperature**: the first ACPI thermal zone's reading, best-effort. Windows only answers this
  query for a process running as Administrator; running GlassLedge normally, or on a PC that
  doesn't expose this reading at all, shows "n/a" instead of a number.

For the time of day, use the [Clock](../clock) plugin's **Fill** face.

The level glides to each new reading once a second. The liquid turns coral at 75% and up,
so a busy machine stands out. The number and label are drawn twice, in the glass's text colour and clipped to
the liquid in the liquid's, so they read wherever the level crosses them.

There's no glass card: `plugin.json` sets `"chrome": "none"`. The glass itself is a see-through night by
default, with a soft shadow; pick **None** for the glass to show only the liquid. In Windows High Contrast
GlassLedge draws its card anyway and the gauge follows the theme's colours.

## Using it

1. Open GlassLedge > **General** > **Allow plugins**.
2. **Add pane** > **Fill gauge**. It starts on CPU.
3. Right-click > **Show** > **CPU** or **Memory**.
4. Right-click > **Fill colors…** for the liquid, the liquid at 75% and up, and the glass. Each pane keeps its own choice and colours, in `%APPDATA%\GlassLedge\plugin-data\fill-gauge`.
5. Right-click > **Size** for Small (160 px), Medium (240 px, the default), Large (320 px) or Extra large (420 px).

Fan speed isn't offered: Windows has no standard way for an app to read it without a vendor driver.

## The files

| File | What it is |
| --- | --- |
| [`plugin.json`](plugin.json) | The manifest: id `fill-gauge`, entry assembly and class, square `sizes`, `"chrome": "none"`. |
| [`FillGauge.csproj`](FillGauge.csproj) | The project, copied from `plugins/orbit-clock`. |
| [`FillGaugePlugin.cs`](FillGaugePlugin.cs) | The `IWidgetPlugin` entry point. |
| [`FillGaugeView.cs`](FillGaugeView.cs) | The pane: readings once a second, the **Show** and **Fill colors…** menu items (`IWidgetMenu`). |
| [`FillFace.cs`](FillFace.cs) | The drawing: glass, waved liquid and labels on a 160 x 160 canvas. |
| [`SystemReadings.cs`](SystemReadings.cs) | CPU and memory use from Windows. |
| [`FillColors.cs`](FillColors.cs) | The metric choice, the three colours, hex reading and writing, and the per-pane store. |
| [`FillColorsWindow.cs`](FillColorsWindow.cs) | The colour window. |
