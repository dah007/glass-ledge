# Chromeless plugin chrome + Clock plugin

## Intent and why

The user wants a new plugin: a transparent clock/date widget, where the time renders in a plain
colour (white, for now) with no visible background — closer to a desktop icon's caption than to a
GlassLedge folder widget. Today every widget, plugin or folder, is drawn inside a shared "glass
card" that the host owns: a tinted background, a border ring whose alpha is fixed at `0xE6`
regardless of the chosen tint, and an optional gloss sheen. The opacity math in
`WidgetPalette.GlassAlpha` deliberately raises a too-transparent tint back up for legibility, so
there is no way to reach "no background at all" through the existing colour picker. A literally
transparent clock needs the host to be willing to skip the card for a widget, not just a new
plugin project.

The user also flagged that this isn't just about the clock: other future plugins may likewise not
want to sit "inside" the parent glass card. So the mechanism being added here is general — any
plugin can opt out of the card — and Clock is the first plugin to use it.

## Goals

- A plugin can declare, in its own `plugin.json`, that it wants no card: no tint, no border, no
  gloss, no inset padding. Its `CreateBody()` element is the whole widget; nothing else is drawn
  around it.
- Clock, a new plugin shipped with the app, uses this to show the time and date in white text
  floating directly on the desktop, updating live.
- The opt-out is a manifest declaration, checked once when the widget is created — not a runtime
  toggle the person flips from a menu (that's future work if anyone asks for it).
- Existing plugins (Search box) and folder widgets are unaffected; chrome stays the default.

## Non-goals

- No generic per-widget "transparent" checkbox in the right-click menu. This is a plugin-manifest
  decision, not a person-facing setting, for this round.
- No changes to folder widgets. They keep the glass card unconditionally.
- No support for a plugin that wants *some* chrome elements but not others (e.g. border but no
  tint). It's glass or nothing.
- Not reworking `PluginTheme`/`WidgetPalette`'s wallpaper-contrast math (`WidgetPalette.ForBackground`,
  `GlassAlpha`). Clock doesn't need it and doesn't touch it.
- Clock's own code carries no High-Contrast logic. It binds its text the normal way
  (`PluginTheme.Bind(..., PluginTheme.Text)`, as in `getting-started.md`'s sample); see below for
  why that's enough.

## Anti-goals

- A clock that's unreadable on a light wallpaper because it's just flat white text with nothing
  behind it. Desktop icon captions avoid this with a soft dark shadow behind the glyphs; Clock
  should do the same rather than ship something that only works on dark wallpapers.
- A chromeless widget that disappears or becomes unreadable under Windows High Contrast — the one
  case every other widget in the app already treats as non-negotiable (`WidgetPalette.HighContrast`,
  `docs/plugins/theming.md`'s "colours only through PluginTheme" rule). `chrome: "none"` must not
  carve out an exception to that.
- A manifest flag so narrowly named (e.g. `"clockStyle"`) that the next chromeless plugin needs
  its own bespoke field.

## Constraints

- Plugins may not draw their own window ("no windows of its own" — `plugins/README.md`). The card
  is host-owned; opting out means the host draws *less*, not that the plugin draws its own
  background.
- `plugin.json` is read before any plugin code runs (`PluginManifestReader`), so the chrome choice
  has to be a manifest field, validated the same way `size` is.
- `apiVersion` is about the `IWidgetPlugin`/`IWidgetContext` C# contract. A manifest-only field is
  additive and doesn't need an `apiVersion` bump.
- `PluginWidgetWindow` is shared by every plugin widget; the change must leave Search box's
  behaviour (tint, gloss, Color/Glossy menu items) exactly as it is today.
- Windows High Contrast already overrides every widget's chosen colours unconditionally
  (`PluginWidgetWindow.ApplyColor`'s `SystemParameters.HighContrast` branch, `WidgetPalette.HighContrast`).
  `chrome: "none"` is a cosmetic opt-out for the normal case, not an accessibility opt-out — it must
  compose with that existing behaviour, not bypass it.

## Approaches considered

1. **Plugin draws its own transparent window.** Rejected: breaks the "no windows of its own" rule,
   and every plugin would reimplement dragging, layering, Always-on-top and the right-click menu
   that the host already gives them for free.
2. **Push the tint's alpha all the way to 0 via the existing colour picker.** Rejected: the border
   ring's alpha is fixed, and `GlassAlpha` actively raises a too-low alpha back up for legibility.
   Would need to special-case alpha 0 throughout `WidgetPalette`, which is a readability safeguard
   for *every* widget, not something to weaken for one plugin.
3. **Manifest-declared chrome, host skips the card for that widget.** Chosen. Small, localised
   change (`PluginManifest`, `PluginManifestReader`, `PluginWidgetWindow`), reusable by any future
   plugin, and it doesn't touch folder widgets or the colour/opacity logic other widgets rely on.

## The decided how

### Manifest field: `"chrome"`

Optional string in `plugin.json`, `"glass"` (default, today's behaviour) or `"none"`:

```json
{
  "...": "...",
  "chrome": "none"
}
```

A string rather than a bool so a future third option (if one is ever needed) doesn't require a
new field. `PluginManifestReader.Parse` validates it the same way it validates `size`: unknown
values are a parse error, same as a malformed `size`. `PluginManifest` gets a `Chrome` property
(an enum `PluginChrome { Glass, None }` in `GlassLedge.Core.Models`, read from the string).

### `PluginWidgetWindow`

When `Manifest.Chrome == PluginChrome.None`, the card's visual state depends on
`SystemParameters.HighContrast`. Two different things change at two different times:

- The **card's geometry** — whether `Card` has a background/border/padding at all, and therefore
  the window's outer size (today's `+24` chrome inset, or none) — is decided **once, at
  construction**, from the HC state at that moment. It is not re-evaluated later. Every other
  widget's size is already HC-invariant (HC only ever changed colours, never geometry, before this
  feature); giving chrome:none geometry a live resize would be new, riskier, not something this
  round builds. A person who toggles HC while a Clock widget already exists keeps that widget's
  existing geometry until they remove and re-add it — a known, documented limitation, not a bug to
  chase down here.
- **Colours and the gloss sheen** keep working exactly like today: re-evaluated at construction
  and again from `RefreshColor()` on a system/wallpaper change, using the *current* HC state each
  time. This is the existing mechanism, unchanged.

- **High Contrast on:** render exactly as `"glass"` chrome does today. Same `ApplyColor`/`ApplyGloss`
  calls, same resources, same opaque system-coloured card. `chrome: "none"` has no effect in this
  mode — this is what keeps the anti-goal above satisfied without any HC-specific code in Clock
  itself.
- **High Contrast off:** `Card.Background` is `Transparent`, `Card.BorderThickness` and
  `Card.Padding` are zero (so the widget's outer size equals the manifest `size` exactly — today's
  `+24` chrome inset doesn't apply), and the gloss grid is collapsed. `ApplyColor` is not run with
  a custom palette; instead the window sets `Resources[WidgetTheme.TextBrushKey]` to a plain white
  brush. That's the "white for now" default any `chrome: "none"` plugin's `PluginTheme.Text`-bound
  content gets — a per-window resource override, the same mechanism `ApplyColor` already uses for a
  custom-coloured widget, just a fixed value instead of one computed from a tint. `Settings.BackgroundColor`
  stays unused for this plugin in this mode.
- The **Color…** and **Glossy** context-menu items are hidden (`Visibility.Collapsed`) in both HC
  and non-HC cases — in HC they'd be overridden anyway (true for every widget); outside HC there's
  no card left to tint. **Layer**, **Always on top**, **Remove widget** and the rest of the menu are
  unchanged: a chromeless widget still drags, layers and removes exactly like any other.

Folder widgets and the `"glass"` (default) path are untouched: same `Card`, same `ApplyColor`,
same `ApplyGloss`, same menu, in HC or out of it.

### Clock plugin (`plugins/clock/`)

Modelled on `plugins/search-box/`, the reference example:

- `plugin.json`: `id: "clock"`, `chrome: "none"`, a fixed `size` sized for `HH:mm` plus a date
  line (builder picks exact numbers — see below).
- `ClockPlugin.cs`: `IWidgetPlugin.CreateBody` returns a `ClockView` (or inline `StackPanel`),
  mirroring `SearchBoxPlugin`.
- The view: two `TextBlock`s (time, date), with a soft dark drop shadow (`Effect` of a
  `DropShadowEffect`, low opacity, small blur/depth, a fixed dark colour regardless of theme)
  behind the text so it stays readable over light wallpaper — the same reason desktop icon
  captions use a shadow, which is the comparison the user drew between this and "part of the
  desktop." The shadow is harmless under High Contrast too: HC renders the normal opaque card
  behind it (see above), so the shadow is simply redundant there, not wrong.
- Foreground colour: `PluginTheme.Bind(text, TextBlock.ForegroundProperty, PluginTheme.Text)` —
  the same call `getting-started.md`'s sample already uses for Search box. Clock does **not**
  hardcode a brush. The "white for now" request is satisfied by what `PluginWidgetWindow` puts in
  that resource for a non-HC `chrome: "none"` widget (above); the same binding is what makes High
  Contrast "just work" with zero HC-aware code in the plugin. This is also why the manifest-level
  mechanism, not a plugin-level one, was the right place to decide this.
- A `DispatcherTimer` (interval one minute) updates both text blocks on tick and is stopped on
  `context.Closed`, per the getting-started pattern. Time is `DateTime.Now.ToString("t")`, date is
  `DateTime.Now.ToString("d")` — current-culture short formats, not a hard-coded pattern, so the
  widget follows the person's Windows locale/format settings the way the rest of Windows does.
- `AutomationProperties.SetName` on the root element for screen readers (e.g. "Clock, 3:45 PM,
  Tuesday, December 1").
- Shipped with the app: `Clock.csproj`'s `StageForGlassLedge` target (like Search box's), one
  `ProjectReference` line in `GlassLedge.App.csproj`, added to `GlassLedge.slnx`.

### Docs

- `docs/plugins/manifest.md`: new `chrome` row in the field table, plus a short paragraph (near
  `size`'s note about the glass) explaining `"none"` and pointing at Clock as the example.
- `docs/plugins/getting-started.md`: a short optional callout after step 3 — "if your widget
  shouldn't sit in the glass card at all, see Clock and the `chrome` field."
- `docs/plugins/theming.md`: a one-line note next to the "colours only through PluginTheme" rule —
  `chrome: "none"` doesn't exempt a plugin from it; it's *how* GlassLedge keeps a chromeless widget
  High-Contrast-correct without the plugin doing anything special.
- `plugins/README.md`: add a `clock` row to the plugin table.
- `plugins/clock/README.md`: what it is, why `chrome: none`, how to change the format/colour.

### Tests

- `PluginManifestReaderTests`: `chrome` missing → `Glass` (today's behaviour, unchanged); `"none"`
  parses to `PluginChrome.None`; an invalid value is a parse error, matching the `size` error style.
- `GlassLedge.Plugins.Tests`: `ClockPluginTests`/`ClockViewTests` alongside `SearchBoxViewTests`,
  using the existing `FakeWidgetContext` and `Sta` helpers — assert the timer updates the text and
  is stopped on `Closed`, the way `SearchBoxViewTests` checks `TryOpenUri`.
- No new test coverage is proposed for the chromeless rendering path itself
  (`PluginWidgetWindow`'s `Card` visual state, including the High-Contrast-on-vs-off branch) —
  that project has no existing window-level UI tests to extend (confirmed: nothing under `tests/`
  references `PluginWidgetWindow` today), and a screenshot-style test is out of scope here. Noted
  as a gap, not silently skipped. Manual check before shipping: with a Clock widget already
  showing, turn Windows High Contrast on and off in Settings and confirm its colours and gloss
  follow live (its geometry/size is fixed at creation and is expected not to change — see above).

## Decided (builder questions resolved 2026-12-02)

- Time line: 24pt, `DateTime.Now.ToString("t")`. Date line: smaller/secondary, `DateTime.Now.ToString("d")`.
  Both current-culture, not a hard-coded pattern.
- Tick every minute, not every second.
- Drop-shadow parameters (blur radius, opacity, offset): tune for legibility, not pixel-perfect to
  any spec.
- `PluginChrome` is a `public enum` in `GlassLedge.Core.Models`, matching `PluginManifest`'s own
  public-record style — simplest option, no reason to make it internal.
- Exact `size` (width/height) for Clock: still the builder's call, sized to fit 24pt time + the
  date line comfortably.
