# Dashboard gauge

Two needle dials in the style of a car's instrument cluster, in the Orbit 3a colours: a big dial for CPU with
a small one for memory set into its lower-right edge, the way a fuel gauge sits inside a speedometer. It's the
**Inset** design from the redesign canvas ("Dashboard 2 · Inset").

- The big dial runs 0–100 with numerals every 20; the small one has ticks every 25.
- Both scales have a red-line from 75. A reading of 75% or more turns coral, so a busy machine stands out.
- The coral needles glide to each new reading once a second.
- CPU is use across all cores, from Windows' own counters (no extra software, no admin rights). Memory is
  physical memory in use.

There's no glass card: `plugin.json` sets `"chrome": "none"`, so the dials sit straight on the desktop. In
Windows High Contrast GlassLedge draws its card anyway and the dials follow the theme's colours.

## Using it

1. Open GlassLedge > **General** > **Allow plugins**.
2. **Add pane** > **Dashboard gauge**. It starts with CPU in the big dial and memory in the small one.
3. Right-click > **Big dial** or **Small dial** > **CPU** or **Memory** to choose what each shows.
4. Right-click > **Face** > **Dark** (night faces) or **Light** (white faces).
5. Right-click > **Size** for Small (255 x 150), Medium (340 x 200, the default), Large (425 x 250) or Extra large (510 x 300).

Each pane keeps its own choices, in `%APPDATA%\GlassLedge\plugin-data\dash-gauge`.

## The files

| File | What it is |
| --- | --- |
| [`plugin.json`](plugin.json) | The manifest: id `dash-gauge`, entry assembly and class, wide `sizes`, `"chrome": "none"`. |
| [`DashGauge.csproj`](DashGauge.csproj) | The project, copied from `plugins/fill-gauge`. |
| [`DashGaugePlugin.cs`](DashGaugePlugin.cs) | The `IWidgetPlugin` entry point. |
| [`DashGaugeView.cs`](DashGaugeView.cs) | The pane: readings once a second, and the **Big dial**, **Small dial** and **Face** menu items (`IWidgetMenu`). |
| [`DashFace.cs`](DashFace.cs) | The drawing: bezels, faces, scales, needles and numbers on a 340 x 200 canvas, and the Dark, Light and High Contrast palettes. |
| [`DashSettings.cs`](DashSettings.cs) | What each pane saves, and the store that saves it. |
| [`SystemReadings.cs`](SystemReadings.cs) | CPU and memory from Windows (the same code as the Fill gauge). |

Tests: [`tests/GlassLedge.Plugins.Tests/DashGaugeViewTests.cs`](../../tests/GlassLedge.Plugins.Tests/DashGaugeViewTests.cs).
