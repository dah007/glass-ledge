# Search box

A text box with a **Search** button beside it. Type, press Enter or the button, and the web search opens in your default browser. The widget sits on the desktop with the same glass as the folder widgets, and has the same **Color…** and **Glossy** choices, because GlassLedge draws that part.

This is the first GlassLedge plugin and the **reference example**: it is small enough to read in a few minutes and uses every part of the plugin contract. To make your own, start from here: [docs/plugins/getting-started.md](../../docs/plugins/getting-started.md).

## Using it

1. Right-click a pane or the tray icon > **Options** > **General** > **Allow plugins**.
2. Right-click a pane or the tray icon > **Add pane** > **Search box**.
3. Click the box and type; **Enter** or **Search** opens the results; **Esc** gives the keyboard back to the window you were in.
4. Right-click > **Search with** to pick the search engine: **Google**, **Bing**, **Yahoo!** or **DuckDuckGo** (the default). The hint names whichever is chosen, and the pick is saved for this pane as soon as you make it.
5. Right-click it for **Color…**, **Glossy** and **Remove pane**.

## The files

| File | What it is |
| --- | --- |
| [`plugin.json`](plugin.json) | The manifest: id `search-box`, the entry assembly and class, and the contents size (320 x 40). |
| [`SearchBox.csproj`](SearchBox.csproj) | The project. Commented line by line: why `EnableDynamicLoading`, why `Private=false`, how it is staged for the app. |
| [`SearchBoxPlugin.cs`](SearchBoxPlugin.cs) | The entry point (`IWidgetPlugin`). One line: it returns the view. |
| [`SearchBoxView.cs`](SearchBoxView.cs) | The contents: a text box, a hint, a button, and the **Search with** menu item (`IWidgetMenu`). Enter and the button call `Search()`, which asks GlassLedge to open the address. |
| [`SearchBoxStyles.cs`](SearchBoxStyles.cs) | The look of the box and button, in XAML text using the widget's colour names, so they follow the widget's colour, light/dark and High Contrast. |
| [`SearchUrl.cs`](SearchUrl.cs) | Pure logic: the `SearchProvider` enum, each one's engine address, and trimming/limiting/escaping the query. Tested without any UI. |
| [`SearchBoxSettings.cs`](SearchBoxSettings.cs) | The chosen provider and its per-pane JSON store, `%APPDATA%\GlassLedge\plugin-data\search-box\<pane id>.json`. |

## How it maps to the contract

- **Contents only.** No window, no background, no border: GlassLedge's glass is behind it.
- **Theming** is by name (`WidgetTileBrush`, `WidgetAccentBrush`, …). Nothing is hard-coded.
- **Opening the browser** goes through `IWidgetContext.TryOpenUri`, which allows only `http` and `https`.
- **Accessibility:** both controls have names for screen readers; the box and button show an accent ring for keyboard focus.

## Tests

[`tests/GlassLedge.Plugins.Tests`](../../tests/GlassLedge.Plugins.Tests): `SearchUrlTests` (escaping, trimming, length, each provider's engine address) and `SearchBoxViewTests` (searching opens the right address, an empty box opens nothing, the hint shows only while empty and names the chosen provider, picking one from the menu switches and saves it), run against a fake context so no app is needed.

```powershell
dotnet test tests/GlassLedge.Plugins.Tests
```
