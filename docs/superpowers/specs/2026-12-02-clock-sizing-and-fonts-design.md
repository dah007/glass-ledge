# Clock: resizable (Small/Medium/Large/Extra large) and a bundled Roboto font choice

## Intent and why

The user wants Clock's base font much bigger (120px, versus today's fixed 24pt), with the ability
to change the size from the widget's right-click menu, and a font-family choice — starting with one
bundled font, Roboto, with more to be added later. Two conversation decisions already narrowed the
design:

- **Sizing mechanism:** reuse the existing `WidgetSize` (Small/Medium/Large/Extra large) menu that
  folder widgets already have ("size should be controlled the way the main windows are
  controlled"), rather than inventing a separate "Font size" control.
- **Font sourcing:** bundle the actual Roboto font file(s) with the Clock plugin, so it renders as
  real Roboto everywhere, rather than relying on the person having it installed.

Today, a plugin widget's size is a single fixed `{width, height}` in `plugin.json`, read once at
construction and never touched again — plugin widgets have never resized, unlike folder widgets.
Giving Clock a Size menu means plugin widgets gaining that capability for the first time.

## Goals

- Clock's right-click menu gains a **Size** submenu (Small/Medium/Large/Extra large, checkable),
  identical in spirit to a folder widget's, persisted per widget.
- Clock's right-click menu gains a **Font** submenu listing the plugin's declared fonts
  (just Roboto for now), checkable, persisted per widget.
- Picking a size or font updates the widget live — both the window's size and Clock's own
  rendering (font size, font family) — with no restart needed.
- Roboto actually renders as Roboto, bundled with the plugin, not dependent on the person's system.
- Both the Size and Font menus are a **general, reusable plugin capability** (manifest opt-in), the
  same way `chrome: "none"` is — Clock is the first plugin to use them, not the only one that ever
  could.

## Non-goals

- No change to folder widgets. They keep their own `WidgetSize`/`ApplySize()` untouched.
- No font *picker UI* beyond a fixed, plugin-declared list in the menu — no "browse your fonts"
  dialog, no live preview. The list comes from `plugin.json`; the person checks one.
- No change to Search box or any other existing plugin's sizing — a plugin that doesn't declare
  `sizes`/`fonts` in its manifest gets no new menu items and behaves exactly as today.
- Not solving font licensing in general — just Roboto (Apache 2.0, bundling-friendly) for this
  round; the user will add more fonts later.

## Anti-goals

- A "Roboto" menu choice that silently renders in a fallback system font because the file wasn't
  actually bundled or wasn't referenced correctly — the whole point of bundling is that it reliably
  looks like Roboto.
- A size change that resizes the window but leaves the text the same size (or vice versa) — size
  and font-size must move together from the person's point of view.
- A plugin widget whose size changes but whose on-screen position becomes inconsistent (growing
  off-screen, or shifting from where the person put it). Folder widgets already solve this
  (`KeepOnScreen`); the plugin version should too.

## Constraints

- Plugin widget geometry has one existing fixed-at-construction rule already in place (the
  chrome:none card presence, `_cardRemoved` — see `docs/superpowers/specs/2026-12-01-clock-plugin-chromeless-design.md`).
  That rule is about whether the **card** exists, decided once; it is orthogonal to and unaffected
  by this work. The window's overall **size**, by contrast, must now be able to change live — a new
  axis, not a relaxation of the existing one.
- `PluginManifestReader`'s current bounds (`MinWidth`/`MaxWidth` 120–800, `MinHeight`/`MaxHeight`
  24–400) were sized for Search box and today's Clock. A 120px-base clock's larger tiers need more
  room than 800×400 allows (see sizing below) — the bounds need to move, deliberately and by a
  stated amount, not be silently bypassed.
- Plugins are loaded into their own `AssemblyLoadContext` per `plugins/clock/README.md`'s
  description of the loader. A plugin's own bundled resources (the font files) must be reachable
  from that plugin's own assembly location, not assumed to be resolvable the way the main app's own
  resources are.
- `IWidgetContext` is deliberately small (`docs/plugins/api.md`: "What one widget may ask of
  GlassLedge" / "What the plugin does not get"). Any addition here is permanent API surface every
  future plugin sees — keep it to the minimum that makes Size/Font actually usable from plugin code.
- `PluginManager.Create` calls `instance.CreateBody(context)` *before* `PluginWidgetWindow` exists
  (`src/GlassLedge.App/PluginManager.cs:140-174`), for every widget, every time — both "Add plugin
  widget" and restoring a saved widget at startup go through this one method. `Size`/`FontFamily`
  must already be correct on `context` by the time `CreateBody` runs, so the resolution can't live
  in `PluginWidgetWindow` as an earlier draft of this doc assumed — see the `PluginWidgetContext`
  section below, which this constraint shaped directly. `PluginManager.cs` does need a small, in-scope
  change (passing `manifest`/`settings` into the `PluginWidgetContext` constructor it already calls).

## Approaches considered

### Sizing

1. **Clock-specific resize logic hardcoded into the host.** Rejected per the user's own direction:
   reuse the mechanism folder widgets already have, not a bespoke one.
2. **A general, manifest-opt-in Size capability reusing `WidgetSize`.** Chosen. `plugin.json` gains
   an optional `sizes` field (one `PluginSize` per `WidgetSize` tier) alongside the existing `size`;
   presence of `sizes` is what turns on the Size submenu, exactly as `chrome: "none"` works today.
   `PluginWidgetWindow` gets a `Size` submenu and an `ApplySize()` method, directly modelled on
   `FolderWindow`'s.

### Telling the plugin's own content about a size/font change

1. **Rebuild the whole widget** (call `CreateBody` again) on every change. Rejected: throws away
   the plugin's state for no reason (a timer, in Clock's case) and the API doc already says
   `CreateBody` is called **once** per widget — changing that contract is a bigger, riskier change
   than this feature needs.
2. **A small addition to `IWidgetContext`**: read-only `Size`/`FontFamily` properties plus one new
   event, mirroring the existing `Closed` event exactly. Chosen. The plugin reads the current
   values once (at construction, same as it already does for everything else) and re-reads them
   when the event fires. No new concept — it's the same shape as `Closed`, just for a different
   trigger.

### Bundling Roboto

1. **Embed the font files as WPF `Resource` items, reference via `pack://application:,,,/Clock;component/...`.**
   This is the normal WPF way to bundle a font in a *referenced* assembly. Rejected for this
   specific case: GlassLedge plugins load into their own `AssemblyLoadContext`
   (`PluginLoadContext`), and WPF's pack URI resolution for a non-entry assembly depends on that
   assembly being found by simple-name search across loaded assemblies — a cross-ALC edge case this
   codebase hasn't exercised anywhere else, and not worth the risk of a font that silently fails to
   resolve only in the shipped (not dev-run) app.
2. **Ship the `.ttf` files as loose files staged next to `Clock.dll`, loaded via `FontFamily`'s
   file-path-plus-`#FamilyName` syntax, resolved from the plugin's own assembly location.** Chosen.
   Robust, simple, and uses exactly the mechanism the plugin loader already relies on (the plugin's
   own folder, found via `Assembly.Location`) rather than a WPF resource-resolution path this
   codebase has never used for a dynamically-loaded assembly.

## The decided how

### Manifest (`plugin.json`)

Two new optional fields, read the same way `chrome` is (`PluginManifestReader`, errors collected
the same way):

```json
{
  "...": "...",
  "sizes": {
    "small":      { "width": 300, "height": 110 },
    "medium":     { "width": 600, "height": 230 },
    "large":      { "width": 800, "height": 310 },
    "extraLarge": { "width": 980, "height": 390 }
  },
  "fonts": ["Roboto"]
}
```

- `sizes`: optional. All four keys required if present (same all-or-nothing validation style as
  `size`'s width/height pair today). When present, `PluginManifest.Sizes` is populated and the host
  shows the Size submenu; `size` (singular) is then unused for this plugin — `sizes.medium` is the
  default/fallback. When absent, behaviour is exactly as today (Search box: no Size submenu, `size`
  still works as the one fixed dimension).
- `fonts`: optional, a non-empty array of plain display names (not file paths — the plugin's own
  code maps a name to an actual bundled font). When present, the host shows the Font submenu, one
  checkable item per name; the first entry is the default. When absent, no Font submenu.
- `PluginManifestReader.MaxWidth` moves from 800 to 1000, `MaxHeight` from 400 to 420 — a
  deliberate, stated change to fit Clock's `extraLarge` tier (see sizing numbers below), not a
  general loosening. `MinWidth`/`MinHeight` are unchanged.

### `PluginManifest` (Core)

```csharp
public sealed record PluginManifest(
    ..., // unchanged existing parameters
    PluginChrome Chrome = PluginChrome.Glass,
    IReadOnlyDictionary<WidgetSize, PluginSize>? Sizes = null,
    IReadOnlyList<string>? Fonts = null);
```

`WidgetSize` (`GlassLedge.Core.Models.WidgetSize`) is the existing folder-widget enum, reused as-is
— its doc comment gets a one-line addition noting it's also used by resizable plugin widgets, since
"2 x 2 grid" etc. is folder-specific phrasing that no longer describes every use.

### `PluginWidgetSettings` (Core)

```csharp
/// <summary>The chosen widget size, for a plugin that declares "sizes". Unused otherwise.</summary>
public WidgetSize? Size { get; set; }

/// <summary>The chosen font, for a plugin that declares "fonts". Null means the manifest's first/default.</summary>
public string? FontFamily { get; set; }
```

`Size` defaults to `null` until first read; `PluginWidgetWindow` treats `null` as `WidgetSize.Medium`
(the same default `FolderWindowSettings.Size` uses) the first time a `sizes`-declaring plugin widget
is shown, and persists that choice from then on — mirroring how `BackgroundColor`/`GlossEnabled`
already work (null/default until the person picks something).

### `IWidgetContext` / `PluginApi`

```csharp
public interface IWidgetContext
{
    // ... existing members unchanged ...

    /// <summary>The widget's current size tier, or null if its plugin doesn't declare "sizes".</summary>
    WidgetSize? Size { get; }

    /// <summary>The widget's current font name, or null if its plugin doesn't declare "fonts".</summary>
    string? FontFamily { get; }

    /// <summary>Raised when the person changes Size or Font from the right-click menu.</summary>
    event EventHandler? DisplayChanged;
}
```

Exactly the same shape as the existing `Closed` event — a plugin that cares subscribes once, in its
constructor, and re-reads `context.Size`/`context.FontFamily` when it fires. A plugin that doesn't
declare `sizes`/`fonts` never sees this event fire (nothing to change) and can ignore it entirely.

**Ordering constraint this must satisfy (found during the builder check):** `PluginManager.Create`
calls `instance.CreateBody(context)` *before* `new PluginWidgetWindow(...)` exists
(`src/GlassLedge.App/PluginManager.cs:140-174`) — for both "Add plugin widget" and restoring every
saved widget at startup. So `Size`/`FontFamily` cannot be resolved by `PluginWidgetWindow` the first
time, as earlier drafts of this doc implied: `ClockView`'s constructor reads `context.Size` before
any `PluginWidgetWindow` exists to have resolved it. The resolution has to happen *in
`PluginWidgetContext` itself*, eagerly, in its own constructor — the one thing that's guaranteed to
run before `CreateBody`. `PluginWidgetContext` becomes the single source of truth for the *current*
Size/FontFamily, not just a pass-through:

```csharp
internal sealed class PluginWidgetContext : IWidgetContext
{
    internal PluginWidgetContext(string pluginId, Guid widgetId,
        PluginManifest? manifest = null, PluginWidgetSettings? settings = null)
    {
        PluginId = pluginId;
        WidgetId = widgetId;
        Size = manifest?.Sizes is not null ? settings?.Size ?? WidgetSize.Medium : null;
        FontFamily = manifest?.Fonts is not null ? settings?.FontFamily ?? manifest.Fonts[0] : null;
    }

    public WidgetSize? Size { get; private set; }
    public string? FontFamily { get; private set; }
    // ... PluginId, WidgetId, Closed, TryOpenUri unchanged ...

    internal void UpdateDisplay(WidgetSize? size, string? fontFamily)
    {
        Size = size;
        FontFamily = fontFamily;
        DisplayChanged?.Invoke(this, EventArgs.Empty); // same try/catch discipline as RaiseClosed
    }
}
```

`manifest`/`settings` are optional (default `null`, resolving both properties to `null`) so the two
existing `new PluginWidgetContext("p", Guid.NewGuid())` call sites in
`tests/GlassLedge.AppTests/PluginHostTests.cs` keep compiling and keep their current meaning
unchanged. `PluginManager.Create` passes `plugin.Manifest` and `saved` (the `PluginWidgetSettings`)
into the constructor it already calls, before `CreateBody`:

```csharp
var context = new PluginWidgetContext(plugin.Manifest.Id, saved.Id, plugin.Manifest, saved);
var body = instance.CreateBody(context);   // context.Size/FontFamily are already correct here
var window = new PluginWidgetWindow(saved, plugin.Manifest, body, context, app);
```

`PluginWidgetWindow.ApplySize()` reads `_context.Size` (never recomputes `Settings.Size ?? Medium`
itself) to pick the `PluginSize` tier — one formula, computed once, in one place. When the person
picks a new Size or Font from the menu, the click handlers update `Settings.Size`/`FontFamily` (for
persistence) and call `_context.UpdateDisplay(newSize, newFontFamily)`, then `ApplySize()` again to
resize the window from the now-current `_context.Size`.

### `PluginWidgetWindow` (App)

- **Size submenu**: new `MenuItem`s (`SizeSmallItem`, `SizeMediumItem`, `SizeLargeItem`,
  `SizeExtraLargeItem`, `Tag`-driven like `FolderWindow`'s), shown only when `Manifest.Sizes is not
  null`; hidden otherwise (same visibility-toggling pattern already used for `ColorMenuItem`/
  `GlossItem` on a chrome:none plugin).
- **Font submenu**: built dynamically from `Manifest.Fonts` at `ContextMenu_Opened` time, one
  checkable `MenuItem` per name — the same "fill a submenu from a list" pattern `PluginMenu.Fill`
  and `LayerMenu.Fill` already use elsewhere in this file, so a new `FontMenu.Fill(...)` helper
  follows that existing precedent rather than inventing a new one.
- **`ApplySize()`**: the constructor's inline `Width`/`Height` calculation becomes a method (mirrors
  `FolderWindow.ApplySize()`): reads `Manifest.Sizes[Settings.Size ?? WidgetSize.Medium]` when
  `Manifest.Sizes is not null` (else the existing single `manifest.Size ?? new PluginSize(320, 40)`
  path, unchanged), sets `BodyHost.Width/Height`, and adds the existing chrome inset (`_cardRemoved`
  — untouched by this change) to get the outer `Width`/`Height`. Called at construction, and again
  from the Size menu's click handler, followed by `KeepOnScreen()` (a widget whose size just grew
  must not end up partly off-screen — the same call `FolderWindow` doesn't currently need here
  because its `ApplySize()` never moves `Left`/`Top`, but a plugin widget growing well past 800px
  wide makes this worth doing explicitly).
- Both menu handlers persist to `Settings` (`SaveSettings()`), then call the new
  `_context.RaiseDisplayChanged()` so Clock's own content updates — the same sequence `Color_Click`/
  `Gloss_Click` already follow for their own settings.

### `PluginWidgetContext` (App)

Gains settable-internally `Size`/`FontFamily` backing fields (set by `PluginWidgetWindow` when the
person picks one) and `RaiseDisplayChanged()`, written the same defensive way `RaiseClosed()`
already is (plugin code in the handler can't break the host).

### Clock plugin

- `plugin.json` gets `sizes` (four tiers, numbers below) and `fonts: ["Roboto"]`.
- **Sizing table**, Clock's own (not the host's) — maps each tier to a time-text font size and a
  date-text font size, proportioned from today's 24pt-time/14pt-date ratio, with Medium as the
  120px "base" tier the user asked for:

  | Tier | Time font | Date font | Content box (matches `sizes` above) |
  | --- | --- | --- | --- |
  | Small | 60px | 24px | 300 × 110 |
  | Medium (default) | 120px | 48px | 600 × 230 |
  | Large | 160px | 64px | 800 × 310 |
  | Extra large | 200px | 80px | 980 × 390 |

  `ClockView` reads `context.Size` once at construction and on `DisplayChanged`, looks up this table,
  and sets `TimeText.FontSize`/`DateText.FontSize` accordingly (falling back to Medium if `Size` is
  null, which shouldn't happen once `sizes` is declared, but keeps the plugin defensive).
- **Font loading**: Roboto's `.ttf` file(s) ship in `plugins/clock/Fonts/`, staged alongside
  `Clock.dll` by the same `StageForGlassLedge` target (adding `Fonts\*.ttf` to its file list and
  destination). `ClockView` builds the `FontFamily` from the plugin's own assembly location:

  ```csharp
  var fontsFolder = new Uri(Path.Combine(Path.GetDirectoryName(typeof(ClockView).Assembly.Location)!, "Fonts") + "\\");
  var roboto = new FontFamily(fontsFolder, "./Roboto-Regular.ttf#Roboto");
  ```

  and applies it to both `TextBlock`s on construction and on `DisplayChanged` (reading
  `context.FontFamily`, mapping the name `"Roboto"` to this `FontFamily` instance — the mapping
  lives in Clock's own code, since the host only ever deals in plain names, never font objects).
- Roboto's Regular weight only, for this round (matches today's single-weight rendering; adding
  bold/italic is a later "add more fonts" concern, not blocking this one).
- **Sourcing the actual file** (flagged during the builder check): no `.ttf` exists anywhere in this
  repo today, and bundling a real file — not a name that silently falls back — is this design's
  whole point. Outbound network access from this environment is confirmed working (checked by
  curling a GitHub raw-content host directly). The plan fetches Roboto's Regular weight from
  Google's own font repository during implementation; if that step fails in whatever environment
  actually executes the plan, it stops and asks the person to supply the `.ttf` file rather than
  silently skipping the bundling step or falling back to a system font.

### Docs

- `docs/plugins/manifest.md`: new `sizes` and `fonts` rows, with the Clock plugin as the example for
  both, and the updated `MaxWidth`/`MaxHeight` values.
- `docs/plugins/api.md`: document the three new `IWidgetContext` members next to the existing table.
- `docs/plugins/getting-started.md`: a short pointer to Clock for "if your widget wants a resizable
  Size menu or a font choice," alongside the existing chrome:none pointer.
- `plugins/clock/README.md`: updated for the new size table, the bundled font, and where to add
  another font later (the exact thing the user said they'd do).

### Tests

- `PluginManifestReaderTests`: `sizes` missing → `Sizes` null, today's behaviour; all four tiers
  present → populated dictionary; a tier missing → rejected with a clear error; `fonts` missing →
  null; present → populated list; empty array → rejected (a declared-but-empty font list is
  meaningless).
- A pure test for Clock's tier→font-size table (mirrors `PluginChromeTests`' style): each
  `WidgetSize` maps to the expected time/date font sizes.
- `ClockViewTests`: constructing with a given `context.Size` sets the right initial font sizes;
  raising `DisplayChanged` after changing `context.Size` (via a settable `FakeWidgetContext`, which
  needs `Size`/`FontFamily` setters and a `RaiseDisplayChanged()` method added, mirroring its
  existing `RaiseClosed()`) updates them live; the `FontFamily` actually resolves to a `GlyphTypeface`
  that reports `"Roboto"` (a real check that the bundled file loaded, not just that the property was
  set — see Review Focus).

## What's left to the builder

- The exact table values above are a starting proposal, proportioned from today's 24/14 ratio —
  tune by eye once Clock is actually resizable; they are not pixel-sacred.
- Exact wording/order of the Size and Font submenus' labels (match `FolderWindow`'s "Small",
  "Medium", "Large", "Extra large" exactly for consistency).
- Where exactly in `plugins/clock/Fonts/` the file lives and its exact filename
  (`Roboto-Regular.ttf` assumed above) — depends on which exact release of Roboto is sourced from
  Google Fonts' own distribution.
- Whether `FontMenu.Fill` becomes its own file (`FontMenu.cs`, matching `PluginMenu.cs`/
  `LayerMenu.cs`) or a private method on `PluginWidgetWindow` — follow whichever existing precedent
  reads more consistently once both are side by side.
