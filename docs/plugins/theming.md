# Theming: matching the widget

GlassLedge works out every widget's colours: light or dark, High Contrast, Windows transparency, the wallpaper and
the colour the person picked. It sends them to the plugin, and sends new ones whenever any of that changes. A .NET
plugin using the SDK never handles them itself: `GlassWidgetWindow` draws the glass with them and puts them in its
resources under fixed names. The plugin's controls only need to use those names.

## The names

`GlassLedge.PluginSdk.PluginTheme` lists them. In XAML use them as `DynamicResource` keys:

| Constant | Resource key | Use for |
| --- | --- | --- |
| `PluginTheme.Text` | `WidgetTextBrush` | Main text. Readable whatever colour the widget is. |
| `PluginTheme.SecondaryText` | `WidgetSecondaryTextBrush` | Hints and captions. |
| `PluginTheme.Tile` | `WidgetTileBrush` | Fill of inputs and buttons. |
| `PluginTheme.TileHover` | `WidgetTileHoverBrush` | The tile under the mouse. |
| `PluginTheme.Accent` | `WidgetAccentBrush` | Focus rings and highlights. |
| `PluginTheme.Border` | `WidgetBorderBrush` | The widget's rim colour. |

In code, `PluginTheme.Bind(element, property, key)` does the same as `SetResourceReference`.

These are **dynamic** references: when a `THEME_CHANGED` event arrives, the window replaces the brushes and your
controls repaint. Use `DynamicResource`, never `StaticResource`, and never copy a brush's colour into your own.

A `chrome: "none"` plugin (see [manifest.md](manifest.md)) follows the same rule with no extra code: GlassLedge sends
white text for it outside High Contrast, and the normal High-Contrast-correct colours when High Contrast is on.

## Not using the SDK

The colours are in the API's `theme` query (and in `me`), as `#AARRGGBB` text: `tint`, `border`, `text`,
`secondaryText`, `tile`, `tileHover`, `accent`, the gloss layers, plus `glossy`, `card` and `highContrast` saying what
to draw. Subscribe to `widgetEvents` and repaint on `THEME_CHANGED`, whose `theme` field holds the new colours. See
[graphql-api.md](graphql-api.md).

## Where the styles live

The plugin is its own program, so styles can live anywhere WPF allows: a `.xaml` resource dictionary, XAML text
parsed with `XamlReader`, or code. The Search box keeps its two styles (text box and button) as XAML text in
[`SearchBoxStyles.cs`](../../plugins/search-box/SearchBoxStyles.cs), so the whole look reads in one file. Any of
them can use `{DynamicResource WidgetTextBrush}` and the other names: they are looked up through the widget's window.

## Checklist

- Text and glyphs: `Text` or `SecondaryText`. Don't set a fixed colour.
- Inputs and buttons: `Tile` fill, `TileHover` on hover, an `Accent` border while keyboard-focused, so keyboard users
  can see where they are.
- Don't add a background or border to the whole body. The glass is behind it.
- Give each control an accessible name with `AutomationProperties.SetName`.
- Try it: add the widget, use **Color…** with a pale and a dark colour, toggle Windows light/dark, and turn on a High
  Contrast theme.
