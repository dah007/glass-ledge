# Clock widget sizing Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Give Clock a right-click **Size** submenu (Small/Medium/Large/Extra large, the same
mechanism folder widgets already have), with Medium as the 120px "base" the user asked for, and a
general manifest-opt-in capability any future plugin can reuse. Font-family selection (Roboto,
bundled) is explicitly **out of scope** for this plan — the user asked to build the sizing option
first and will ask for fonts separately.

**Architecture:** `plugin.json` gains an optional `sizes` field (one box size per `WidgetSize`
tier), mirroring how `chrome` opts a plugin into different host behaviour. `PluginWidgetContext`
resolves the widget's current `WidgetSize` once, in its own constructor — the one point guaranteed
to run before `IWidgetPlugin.CreateBody` — and exposes it plus a change event on `IWidgetContext`,
the same shape as the existing `Closed` event. `PluginWidgetWindow` gets a `Size` submenu and an
`ApplySize()` method modelled directly on `FolderWindow`'s. Clock reads the current tier to pick its
own font sizes and re-reads it when the event fires.

**Tech Stack:** .NET 10, WPF, xUnit, the existing `Sta`/`FakeWidgetContext` test helpers.

**Spec:** `docs/superpowers/specs/2026-12-02-clock-sizing-and-fonts-design.md` (this plan implements
the sizing sections only; the Font/`fonts`/Roboto-bundling sections are a later plan).

## Global Constraints

- `sizes` omitted from `plugin.json` behaves exactly as today (`PluginManifest.Sizes` is `null`,
  no Size submenu, single `size` still works) — Search box is unaffected.
- `PluginManager.Create` calls `CreateBody` before `PluginWidgetWindow` exists
  (`src/GlassLedge.App/PluginManager.cs:140-174`, both for "Add plugin widget" and restoring a saved
  widget at startup) — `IWidgetContext.Size` must already be correct by then. The resolution
  (`Settings.Size ?? WidgetSize.Medium`, only when `Manifest.Sizes is not null`) lives in
  `PluginWidgetContext`'s own constructor, computed once, and nowhere else recomputes it —
  `PluginWidgetWindow.ApplySize()` reads `_context.Size`, it never re-derives it from `Settings`.
- `PluginManifestReader.MaxWidth` moves from 800 to 1000, `MaxHeight` from 400 to 420, to fit
  Clock's `extraLarge` tier. `MinWidth`/`MinHeight` are unchanged.
- The existing chrome:none fixed-at-construction rule (`_cardRemoved`, in
  `PluginWidgetWindow.xaml.cs`) is untouched by this work — it governs whether the *card* exists;
  this plan adds a second, genuinely live-updating axis (the widget's *size*) that didn't exist for
  any plugin widget before.
- No Font-family work: no `fonts` manifest field, no `FontFamily` on `IWidgetContext` or
  `PluginWidgetSettings`, no bundled Roboto file, in this plan.

## Review Focus

- A plugin's manifest declares `sizes` with one tier missing (e.g. `extraLarge` absent) — must be
  rejected with a clear error naming the missing tier, not silently treated as "no sizes" or crash
  discovery. Covered by a Task 1 test.
- A size *larger* than the old 800×400 ceiling but within the new 1000×420 one (Clock's own
  `large`/`extraLarge` tiers) must actually be accepted now — a test should prove the ceiling moved,
  not just assert the constant's new value.
- Restoring a saved Clock widget at startup whose `Settings.Size` is `Large` must render at the
  Large tier from the very first frame, not flash at Medium and then jump — this is exactly the
  ordering bug the builder check caught; the fix is covered by a Task 2 test on
  `PluginWidgetContext`'s constructor-time resolution.
- Picking a new Size from the menu while the widget sits near a screen edge must not leave part of
  it off-screen — `KeepOnScreen()` must run after `ApplySize()`, the same order `FolderWindow`
  already uses. No automated test covers this (no window-level test infra exists for
  `PluginWidgetWindow`, the same documented gap as the chrome:none work) — Task 2's code sequences
  it correctly by construction, and Task 3's manual smoke check (Step 13) is where a human
  confirms it by eye.
- Two Clock widgets at different sizes must not affect each other. Covered by a Task 3 test
  (`TwoWidgets_KeepIndependentFontSizes`), extending the same pattern
  `ClockViewTests.EachWidget_HasItsOwnTimer` already uses for timers.

---

## Task 1: `sizes` manifest field (Core)

**Files:**
- Modify: `src/GlassLedge.Core/Models/PluginManifest.cs`
- Modify: `src/GlassLedge.Core/Services/PluginManifestReader.cs`
- Modify: `docs/plugins/manifest.md`
- Test: `tests/GlassLedge.Tests/PluginManifestReaderTests.cs`

**Interfaces:**
- Produces: `PluginManifest.Sizes` — `IReadOnlyDictionary<WidgetSize, PluginSize>?`, last positional
  parameter, default `null`. Task 2/3 read it as `Manifest.Sizes`.
- Produces: `PluginManifestReader.MaxWidth == 1000`, `MaxHeight == 420` (existing public consts,
  new values). Task 3's Clock manifest sizes must fit within these.

- [ ] **Step 1: Write the failing tests**

Add to `tests/GlassLedge.Tests/PluginManifestReaderTests.cs` (add `using GlassLedge.Core.Models;`
if not already present — it was added in the `chrome` work):

```csharp
[Fact]
public void Parse_DefaultsSizesToNull()
{
    var result = PluginManifestReader.Parse(Valid);

    Assert.True(result.IsValid);
    Assert.Null(result.Manifest!.Sizes);
}

[Fact]
public void Parse_AcceptsAllFourSizeTiers()
{
    var json = Valid.Replace("\"entryType\": \"A.B.C\"", """
        "entryType": "A.B.C",
        "sizes": {
          "small": { "width": 300, "height": 110 },
          "medium": { "width": 600, "height": 230 },
          "large": { "width": 800, "height": 310 },
          "extraLarge": { "width": 980, "height": 390 }
        }
        """);

    var result = PluginManifestReader.Parse(json);

    Assert.True(result.IsValid, string.Join(" ", result.Errors));
    Assert.Equal(new PluginSize(300, 110), result.Manifest!.Sizes![WidgetSize.Small]);
    Assert.Equal(new PluginSize(600, 230), result.Manifest.Sizes[WidgetSize.Medium]);
    Assert.Equal(new PluginSize(800, 310), result.Manifest.Sizes[WidgetSize.Large]);
    Assert.Equal(new PluginSize(980, 390), result.Manifest.Sizes[WidgetSize.ExtraLarge]);
}

[Fact]
public void Parse_RejectsSizesMissingATier()
{
    var json = Valid.Replace("\"entryType\": \"A.B.C\"", """
        "entryType": "A.B.C",
        "sizes": {
          "small": { "width": 300, "height": 110 },
          "medium": { "width": 600, "height": 230 },
          "large": { "width": 800, "height": 310 }
        }
        """);

    var result = PluginManifestReader.Parse(json);

    Assert.False(result.IsValid);
    Assert.Contains(result.Errors, error => error.Contains("\"sizes\"") && error.Contains("extraLarge"));
}

[Fact]
public void Parse_RejectsASizesTierOutOfBounds()
{
    var json = Valid.Replace("\"entryType\": \"A.B.C\"", """
        "entryType": "A.B.C",
        "sizes": {
          "small": { "width": 300, "height": 110 },
          "medium": { "width": 600, "height": 230 },
          "large": { "width": 800, "height": 310 },
          "extraLarge": { "width": 1200, "height": 390 }
        }
        """);

    var result = PluginManifestReader.Parse(json);

    Assert.False(result.IsValid);
    Assert.Contains(result.Errors, error => error.Contains("extraLarge") && error.Contains("width"));
}

[Fact]
public void Parse_AcceptsASingleSizeUpToTheRaisedCeiling()
{
    var json = Valid.Replace("\"entryType\": \"A.B.C\"",
        "\"entryType\": \"A.B.C\", \"size\": { \"width\": 980, \"height\": 390 }");

    var result = PluginManifestReader.Parse(json);

    Assert.True(result.IsValid, string.Join(" ", result.Errors));
    Assert.Equal(1000, PluginManifestReader.MaxWidth);
    Assert.Equal(420, PluginManifestReader.MaxHeight);
}
```

- [ ] **Step 2: Run, confirm they fail**

Run: `dotnet test tests/GlassLedge.Tests -c Debug --filter PluginManifestReaderTests`
Expected: `Parse_DefaultsSizesToNull` passes (there's nothing to default yet, but `Sizes` doesn't
exist as a compiled member) — actually this won't compile at all yet (`Sizes` member missing), so
expect a **build error**, same as every other "doesn't exist yet" RED step in this codebase's prior
plans.

- [ ] **Step 3: Add `PluginManifest.Sizes`**

Add `IReadOnlyDictionary<WidgetSize, PluginSize>? Sizes = null` as the last positional parameter of
the `PluginManifest` record (after `Chrome`), with a `<param>` doc comment next to `Chrome`'s. Add
`using GlassLedge.Core.Models;`'s `WidgetSize` is already in the same namespace, no new `using`
needed in `PluginManifest.cs` itself.

- [ ] **Step 4: Refactor `ReadSize` and add `ReadSizes` in `PluginManifestReader.cs`**

Extract the width/height-plus-bounds logic `ReadSize` already has into a helper both the singular
and plural readers can share:

```csharp
private static PluginSize? ReadSizeObject(JsonElement element, string label, List<string> errors)
{
    if (element.ValueKind != JsonValueKind.Object
        || !element.TryGetProperty("width", out var widthElement) || !widthElement.TryGetDouble(out var width)
        || !element.TryGetProperty("height", out var heightElement) || !heightElement.TryGetDouble(out var height))
    {
        errors.Add($"\"{label}\" must look like {{ \"width\": 320, \"height\": 40 }}.");
        return null;
    }

    if (width < MinWidth || width > MaxWidth)
    {
        errors.Add($"\"{label}.width\" must be between {MinWidth} and {MaxWidth}.");
    }

    if (height < MinHeight || height > MaxHeight)
    {
        errors.Add($"\"{label}.height\" must be between {MinHeight} and {MaxHeight}.");
    }

    return new PluginSize(width, height);
}

private static PluginSize? ReadSize(JsonElement root, List<string> errors) =>
    root.TryGetProperty("size", out var element) && element.ValueKind != JsonValueKind.Null
        ? ReadSizeObject(element, "size", errors)
        : null;

private static readonly (string Key, WidgetSize Tier)[] SizeTiers =
[
    ("small", WidgetSize.Small),
    ("medium", WidgetSize.Medium),
    ("large", WidgetSize.Large),
    ("extraLarge", WidgetSize.ExtraLarge),
];

private static IReadOnlyDictionary<WidgetSize, PluginSize>? ReadSizes(JsonElement root, List<string> errors)
{
    if (!root.TryGetProperty("sizes", out var element) || element.ValueKind == JsonValueKind.Null)
    {
        return null;
    }

    if (element.ValueKind != JsonValueKind.Object)
    {
        errors.Add("\"sizes\" must be an object with \"small\", \"medium\", \"large\" and \"extraLarge\".");
        return null;
    }

    var result = new Dictionary<WidgetSize, PluginSize>();
    foreach (var (key, tier) in SizeTiers)
    {
        if (!element.TryGetProperty(key, out var tierElement))
        {
            errors.Add($"\"sizes\" is missing \"{key}\".");
            continue;
        }

        var size = ReadSizeObject(tierElement, $"sizes.{key}", errors);
        if (size is not null)
        {
            result[tier] = size;
        }
    }

    return result;
}
```

Note `ReadSizes` returns a populated (possibly incomplete) dictionary even when errors were added —
that's fine, because `Parse` already discards the whole result and returns `null` for `Manifest`
whenever `errors.Count > 0` (see the existing check right after `var size = ReadSize(...)`). Don't
duplicate that check inside `ReadSizes`.

- [ ] **Step 5: Wire it into `Parse` and bump the bounds**

In `Parse`, after `var chrome = ReadChrome(root, errors);` add `var sizes = ReadSizes(root, errors);`,
and add `sizes` as the last argument to the `new PluginManifest(...)` call. Change `MaxWidth` from
`800` to `1000` and `MaxHeight` from `400` to `420`.

- [ ] **Step 6: Run, confirm they pass**

Run: `dotnet test tests/GlassLedge.Tests -c Debug --filter PluginManifestReaderTests`
Expected: PASS, all cases including every pre-existing one.

- [ ] **Step 7: Run the whole `GlassLedge.Tests` project**

Run: `dotnet test tests/GlassLedge.Tests -c Debug`
Expected: PASS.

- [ ] **Step 8: Document `sizes` in `docs/plugins/manifest.md`**

Add a `sizes` row to the field table, after `chrome`: not required, an object with `small`,
`medium`, `large` and `extraLarge` keys (each `{ "width": …, "height": … }`); presence turns on the
widget's **Size** right-click menu. Update the `size` row's bounds to the new 1000×420 ceiling, and
note `sizes`' tiers share the same bounds. Point at the Clock plugin as the example (lands in Task 3
of this plan).

- [ ] **Step 9: Commit**

```bash
git add src/GlassLedge.Core/Models/PluginManifest.cs src/GlassLedge.Core/Services/PluginManifestReader.cs \
  tests/GlassLedge.Tests/PluginManifestReaderTests.cs docs/plugins/manifest.md
git commit -m "feat: add an opt-in sizes manifest field for plugins"
```

---

## Task 2: Size on `IWidgetContext`, resolved before `CreateBody` runs (App)

**Files:**
- Modify: `src/GlassLedge.PluginApi/IWidgetContext.cs`
- Modify: `src/GlassLedge.App/PluginWidgetContext.cs`
- Modify: `src/GlassLedge.App/PluginManager.cs`
- Modify: `src/GlassLedge.App/PluginWidgetWindow.xaml`
- Modify: `src/GlassLedge.App/PluginWidgetWindow.xaml.cs`
- Modify: `docs/plugins/api.md`
- Test: `tests/GlassLedge.AppTests/PluginHostTests.cs`

**Interfaces:**
- Consumes: `PluginManifest.Sizes` from Task 1.
- Produces: `IWidgetContext.Size` (`WidgetSize?`), `IWidgetContext.SizeChanged` (`event EventHandler?`)
  — Task 3's `ClockView` reads/subscribes to these.
- Produces: `PluginWidgetContext.UpdateSize(WidgetSize? size)` — `internal`, called only by
  `PluginWidgetWindow`.

- [ ] **Step 1: Write the failing `PluginWidgetContext` resolution tests**

Add to `tests/GlassLedge.AppTests/PluginHostTests.cs` (add
`using GlassLedge.Core.Models;` / `using GlassLedge.Core.Services;` as needed for `PluginManifest`,
`PluginWidgetSettings`, `WidgetSize`):

```csharp
[Fact]
public void Size_IsNullWhenTheManifestDeclaresNoSizes()
{
    var manifest = new PluginManifest("p", "P", "1", null, null, 1, "P.dll", "A.B", null);
    var context = new PluginWidgetContext("p", Guid.NewGuid(), manifest, new PluginWidgetSettings());

    Assert.Null(context.Size);
}

[Fact]
public void Size_DefaultsToMediumWhenTheManifestDeclaresSizesAndNoneWasSavedYet()
{
    var sizes = new Dictionary<WidgetSize, PluginSize> { [WidgetSize.Medium] = new(600, 230) };
    var manifest = new PluginManifest("p", "P", "1", null, null, 1, "P.dll", "A.B", null, Sizes: sizes);
    var context = new PluginWidgetContext("p", Guid.NewGuid(), manifest, new PluginWidgetSettings());

    Assert.Equal(WidgetSize.Medium, context.Size);
}

[Fact]
public void Size_UsesTheSavedChoiceWhenOneExists()
{
    var sizes = new Dictionary<WidgetSize, PluginSize> { [WidgetSize.Large] = new(800, 310) };
    var manifest = new PluginManifest("p", "P", "1", null, null, 1, "P.dll", "A.B", null, Sizes: sizes);
    var context = new PluginWidgetContext("p", Guid.NewGuid(), manifest, new PluginWidgetSettings { Size = WidgetSize.Large });

    Assert.Equal(WidgetSize.Large, context.Size);
}

[Fact]
public void UpdateSize_ChangesSizeAndRaisesSizeChanged()
{
    var context = new PluginWidgetContext("p", Guid.NewGuid());
    var raised = 0;
    context.SizeChanged += (_, _) => raised++;

    context.UpdateSize(WidgetSize.Large);

    Assert.Equal(WidgetSize.Large, context.Size);
    Assert.Equal(1, raised);
}
```

- [ ] **Step 2: Run, confirm they fail to compile** (no `Size`/`SizeChanged`/`UpdateSize`, and the
  4-arg constructor doesn't exist yet)

Run: `dotnet test tests/GlassLedge.AppTests -c Debug --filter PluginHostTests`
Expected: build error.

- [ ] **Step 3: Add `Size` and `SizeChanged` to `IWidgetContext`**

```csharp
/// <summary>The widget's current size tier, or null if its plugin doesn't declare "sizes" in plugin.json.</summary>
WidgetSize? Size { get; }

/// <summary>Raised when the person changes the widget's size from the right-click menu.</summary>
event EventHandler? SizeChanged;
```

Add `using GlassLedge.Core.Models;` to `IWidgetContext.cs` for `WidgetSize`.

- [ ] **Step 4: Rework `PluginWidgetContext`**

```csharp
internal sealed class PluginWidgetContext : IWidgetContext
{
    internal PluginWidgetContext(string pluginId, Guid widgetId,
        PluginManifest? manifest = null, PluginWidgetSettings? settings = null)
    {
        PluginId = pluginId;
        WidgetId = widgetId;
        Size = manifest?.Sizes is not null ? settings?.Size ?? WidgetSize.Medium : null;
    }

    public string PluginId { get; }

    public Guid WidgetId { get; }

    public WidgetSize? Size { get; private set; }

    public event EventHandler? Closed;

    public event EventHandler? SizeChanged;

    // TryOpenUri unchanged.

    internal void RaiseClosed() { /* unchanged */ }

    /// <summary>The person picked a new size from the right-click menu. Called only by PluginWidgetWindow.</summary>
    internal void UpdateSize(WidgetSize? size)
    {
        Size = size;
        try
        {
            SizeChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception)
        {
            // Same discipline as RaiseClosed: plugin code ran in a handler; its mistake doesn't break the host.
        }
    }
}
```

Keep `TryOpenUri` and `RaiseClosed` exactly as they are today — only the constructor, `Size` and
`SizeChanged`/`UpdateSize` are new. Add `using GlassLedge.Core.Models;` if not already present (it
is, for `PluginManifest`/`PluginWidgetSettings` are in `GlassLedge.Core.Models` too).

- [ ] **Step 5: Pass `manifest`/`settings` from `PluginManager.Create`**

In `PluginManager.cs`, change:
```csharp
var context = new PluginWidgetContext(plugin.Manifest.Id, saved.Id);
```
to:
```csharp
var context = new PluginWidgetContext(plugin.Manifest.Id, saved.Id, plugin.Manifest, saved);
```
This is the one line that fixes the ordering problem: `context.Size` is now correct *before*
`instance.CreateBody(context)` runs on the next line, because `PluginWidgetContext`'s constructor
resolved it already.

- [ ] **Step 6: Run, confirm the Task 2 tests pass, then the whole `GlassLedge.AppTests` project**

Run: `dotnet test tests/GlassLedge.AppTests -c Debug --filter PluginHostTests`
Expected: PASS, all 4 new facts.

Run: `dotnet test tests/GlassLedge.AppTests -c Debug`
Expected: PASS (pre-existing tests unaffected — the two-arg `PluginWidgetContext` calls elsewhere in
this file still compile against the new optional parameters).

- [ ] **Step 7: Add the Size submenu to `PluginWidgetWindow.xaml`**

Mirror `FolderWindow.xaml`'s Size submenu exactly (same header text, same empty-icon alignment
trick), placed after `GlossItem` and before `LayerItem`:

```xml
<MenuItem x:Name="SizeMenuItem" Header="Size">
    <MenuItem.Icon>
        <Border Width="16" Height="16" />
    </MenuItem.Icon>
    <MenuItem x:Name="SizeSmallItem" Header="Small" Tag="Small" IsCheckable="True" Click="Size_Click" />
    <MenuItem x:Name="SizeMediumItem" Header="Medium" Tag="Medium" IsCheckable="True" Click="Size_Click" />
    <MenuItem x:Name="SizeLargeItem" Header="Large" Tag="Large" IsCheckable="True" Click="Size_Click" />
    <MenuItem x:Name="SizeExtraLargeItem" Header="Extra large" Tag="ExtraLarge" IsCheckable="True" Click="Size_Click" />
</MenuItem>
```

- [ ] **Step 8: Extract `ApplySize()` and wire up the Size menu in `PluginWidgetWindow.xaml.cs`**

Replace the constructor's inline sizing:
```csharp
var size = manifest.Size ?? new PluginSize(320, 40);
BodyHost.Width = size.Width;
BodyHost.Height = size.Height;
var chromeInset = _cardRemoved ? 0 : GlassInset;
Width = size.Width + chromeInset;
Height = size.Height + chromeInset;
```
with a call to a new method, and add that method plus the menu plumbing:

```csharp
private void ApplySize()
{
    var size = Manifest.Sizes is { } sizes ? sizes[_context.Size ?? WidgetSize.Medium]
        : Manifest.Size ?? new PluginSize(320, 40);
    BodyHost.Width = size.Width;
    BodyHost.Height = size.Height;
    var chromeInset = _cardRemoved ? 0 : GlassInset;
    Width = size.Width + chromeInset;
    Height = size.Height + chromeInset;
}

private void Size_Click(object sender, RoutedEventArgs e)
{
    if (sender is not MenuItem { Tag: string tag } || !Enum.TryParse<WidgetSize>(tag, out var size))
    {
        return;
    }

    Settings.Size = size;
    _context.UpdateSize(size); // before ApplySize(), which reads _context.Size to pick the tier
    ApplySize();
    KeepOnScreen(); // a bigger size may push the widget past the screen edge, same as FolderWindow
    Settings.Left = Left;
    Settings.Top = Top;
    _host.SaveSettings();
}
```

In the constructor, replace the inline block above with `ApplySize();`, called where that code used
to run (before `BodyHost.Child = body;`, which stays where it is). Right after `ApplyChrome();` in
the constructor, add `SizeMenuItem.Visibility = Manifest.Sizes is not null ? Visibility.Visible : Visibility.Collapsed;`
— decided once, from the manifest, exactly like `ColorMenuItem`/`GlossItem`'s visibility.

In `ContextMenu_Opened`, next to the existing `GlossItem.IsChecked = Settings.GlossEnabled;` line,
add:
```csharp
SizeSmallItem.IsChecked = _context.Size == WidgetSize.Small;
SizeMediumItem.IsChecked = _context.Size == WidgetSize.Medium;
SizeLargeItem.IsChecked = _context.Size == WidgetSize.Large;
SizeExtraLargeItem.IsChecked = _context.Size == WidgetSize.ExtraLarge;
```

- [ ] **Step 9: Build**

Run: `dotnet build src/GlassLedge.App/GlassLedge.App.csproj -c Debug`
Expected: builds with no errors or new warnings.

- [ ] **Step 10: Run the full suite so far**

Run: `dotnet test tests/GlassLedge.Tests -c Debug` then
`dotnet test tests/GlassLedge.AppTests -c Debug` then
`dotnet test tests/GlassLedge.Plugins.Tests -c Debug`
Expected: PASS on all three (this SDK refuses a combined multi-path `dotnet test` invocation — run
them separately, per the ruling already in the chromeless-plugin work's ledger).

- [ ] **Step 11: Document the new `IWidgetContext` members in `docs/plugins/api.md`**

Add `Size` and `SizeChanged` to the `IWidgetContext` table, next to `Closed`, with the same "a
plugin that doesn't declare `sizes` never sees this fire" framing the design doc uses.

- [ ] **Step 12: Commit**

```bash
git add src/GlassLedge.PluginApi/IWidgetContext.cs src/GlassLedge.App/PluginWidgetContext.cs \
  src/GlassLedge.App/PluginManager.cs src/GlassLedge.App/PluginWidgetWindow.xaml \
  src/GlassLedge.App/PluginWidgetWindow.xaml.cs docs/plugins/api.md tests/GlassLedge.AppTests/PluginHostTests.cs
git commit -m "feat: give plugin widgets a Size menu, resolved before CreateBody runs"
```

---

## Task 3: Clock reacts to Size (plugin)

**Files:**
- Modify: `plugins/clock/plugin.json`
- Modify: `plugins/clock/ClockView.cs`
- Modify: `plugins/clock/README.md`
- Modify: `docs/plugins/getting-started.md`
- Modify: `tests/GlassLedge.Plugins.Tests/FakeWidgetContext.cs`
- Modify: `tests/GlassLedge.Plugins.Tests/ClockViewTests.cs`

**Interfaces:**
- Consumes: `IWidgetContext.Size`/`SizeChanged` from Task 2; the `sizes` manifest field from Task 1.
- Produces: `ClockView.FontSizesFor(WidgetSize)` — `internal static`, a pure lookup, used only
  inside `ClockView` and its own tests.

- [ ] **Step 1: Add `Size`/`SizeChanged` to `FakeWidgetContext`**

```csharp
public WidgetSize? Size { get; set; }

public event EventHandler? SizeChanged;

public void RaiseSizeChanged() => SizeChanged?.Invoke(this, EventArgs.Empty);
```

Add `using GlassLedge.Core.Models;`. This is test infrastructure (mirrors the existing
`RaiseClosed()` pattern) — no dedicated test for the fake itself, same as today.

- [ ] **Step 2: Write the failing test for the font-size lookup table**

```csharp
[Theory]
[InlineData(WidgetSize.Small, 60, 24)]
[InlineData(WidgetSize.Medium, 120, 48)]
[InlineData(WidgetSize.Large, 160, 64)]
[InlineData(WidgetSize.ExtraLarge, 200, 80)]
public void FontSizesFor_MatchesTheSizeTier(WidgetSize size, double expectedTime, double expectedDate)
{
    var (time, date) = ClockView.FontSizesFor(size);

    Assert.Equal(expectedTime, time);
    Assert.Equal(expectedDate, date);
}
```

- [ ] **Step 3: Run, confirm it fails to compile** (`FontSizesFor` doesn't exist)

Run: `dotnet test tests/GlassLedge.Plugins.Tests -c Debug --filter FontSizesFor`
Expected: build error.

- [ ] **Step 4: Implement `FontSizesFor`**

```csharp
internal static (double Time, double Date) FontSizesFor(WidgetSize size) => size switch
{
    WidgetSize.Small => (60, 24),
    WidgetSize.Medium => (120, 48),
    WidgetSize.Large => (160, 64),
    WidgetSize.ExtraLarge => (200, 80),
    _ => throw new ArgumentOutOfRangeException(nameof(size), size, "Unknown widget size."),
};
```

Add `using GlassLedge.Core.Models;` to `ClockView.cs` for `WidgetSize`.

- [ ] **Step 5: Run, confirm it passes**

Run: `dotnet test tests/GlassLedge.Plugins.Tests -c Debug --filter FontSizesFor`
Expected: PASS, all 4 cases.

- [ ] **Step 6: Write the failing tests for `ClockView` reacting to `Size`**

```csharp
[Fact]
public void Construction_SetsFontSizesFromTheContextsCurrentSize()
{
    Sta.Run(() =>
    {
        var context = new FakeWidgetContext { Size = WidgetSize.Large };

        var view = new ClockView(context);

        Assert.Equal(160, view.TimeText.FontSize);
        Assert.Equal(64, view.DateText.FontSize);
    });
}

[Fact]
public void SizeChanged_UpdatesFontSizesLive()
{
    Sta.Run(() =>
    {
        var context = new FakeWidgetContext { Size = WidgetSize.Medium };
        var view = new ClockView(context);

        context.Size = WidgetSize.ExtraLarge;
        context.RaiseSizeChanged();

        Assert.Equal(200, view.TimeText.FontSize);
        Assert.Equal(80, view.DateText.FontSize);
    });
}

[Fact]
public void Construction_FallsBackToMediumWhenContextHasNoSize()
{
    Sta.Run(() =>
    {
        var view = new ClockView(new FakeWidgetContext()); // Size defaults to null

        Assert.Equal(120, view.TimeText.FontSize);
        Assert.Equal(48, view.DateText.FontSize);
    });
}
```

- [ ] **Step 7: Run, confirm they fail** (`ClockView` still hard-codes `FontSize = 24`/`14`)

Run: `dotnet test tests/GlassLedge.Plugins.Tests -c Debug --filter ClockViewTests`
Expected: the three new facts FAIL; the pre-existing ones still pass.

- [ ] **Step 8: Wire `ClockView` up to `Size`/`SizeChanged`**

Replace the two hard-coded `FontSize` assignments with a call to a new `ApplyFontSizes()` method,
and subscribe to the event:

```csharp
internal ClockView(IWidgetContext context)
{
    ArgumentNullException.ThrowIfNull(context);

    HorizontalAlignment = HorizontalAlignment.Center;
    VerticalAlignment = VerticalAlignment.Center;
    Effect = new DropShadowEffect { Color = Colors.Black, Opacity = 0.6, BlurRadius = 6, ShadowDepth = 1 };

    TimeText = new TextBlock { HorizontalAlignment = HorizontalAlignment.Center };
    PluginTheme.Bind(TimeText, TextBlock.ForegroundProperty, PluginTheme.Text);
    Children.Add(TimeText);

    DateText = new TextBlock { HorizontalAlignment = HorizontalAlignment.Center };
    PluginTheme.Bind(DateText, TextBlock.ForegroundProperty, PluginTheme.SecondaryText);
    Children.Add(DateText);

    ApplyFontSizes(context.Size);
    Refresh();

    _timer = new DispatcherTimer { Interval = TimeUntilNextMinute(DateTime.Now) };
    _timer.Tick += (_, _) => Tick();
    _timer.Start();
    context.Closed += (_, _) => _timer.Stop();
    context.SizeChanged += (_, _) => ApplyFontSizes(context.Size);
}

private void ApplyFontSizes(WidgetSize? size)
{
    var (time, date) = FontSizesFor(size ?? WidgetSize.Medium);
    TimeText.FontSize = time;
    DateText.FontSize = date;
}
```

(`Refresh()`, `Tick()`, `TimeUntilNextMinute`, `TimeText`/`DateText`/`Timer` properties are unchanged.)

- [ ] **Step 9: Run, confirm the Task 3 `ClockViewTests` pass, then the whole project**

Run: `dotnet test tests/GlassLedge.Plugins.Tests -c Debug --filter ClockViewTests`
Expected: PASS, all facts including the pre-existing ones.

Run: `dotnet test tests/GlassLedge.Plugins.Tests -c Debug`
Expected: PASS.

- [ ] **Step 10: Add `sizes` to `plugins/clock/plugin.json`**

```json
"sizes": {
  "small":      { "width": 300, "height": 110 },
  "medium":     { "width": 600, "height": 230 },
  "large":      { "width": 800, "height": 310 },
  "extraLarge": { "width": 980, "height": 390 }
},
```

(Keep the existing `"size": { "width": 220, "height": 70 }` or remove it — once `sizes` is present
it's unused per Task 1/2's design, but leaving it costs nothing and documents what the old single
size used to be. Builder's call.)

- [ ] **Step 11: Build everything and run the full suite**

Run: `dotnet build GlassLedge.slnx -c Debug`
Expected: builds with no errors.

Run the three test projects separately (same SDK limitation as before):
`dotnet test tests/GlassLedge.Tests -c Debug`,
`dotnet test tests/GlassLedge.Plugins.Tests -c Debug`,
`dotnet test tests/GlassLedge.AppTests -c Debug`.
Expected: PASS on all three.

- [ ] **Step 12: Update `plugins/clock/README.md` and `docs/plugins/getting-started.md`**

README: describe the Size menu, the four tiers and their font sizes, and that Medium (120px) is the
default — plus where to tune `FontSizesFor` and the manifest's `sizes` block if the numbers need
adjusting. `getting-started.md`: one sentence, next to the existing `chrome` pointer, noting Clock
as the example for a resizable plugin and pointing at `manifest.md`'s `sizes` field.

- [ ] **Step 13: Manual smoke check**

With the app running (Debug build, Clock already staged), right-click a Clock widget: confirm
**Size** is there with four checkable options, the current one checked. Pick each in turn: confirm
the widget visibly grows/shrinks and the clock text scales with it, staying on-screen even near a
screen edge. Remove the widget and add a fresh one: confirm it starts at Medium (120px). This step
needs a human at the screen — no display access in this environment, so note it as deferred rather
than skip it silently.

- [ ] **Step 14: Commit**

```bash
git add plugins/clock/plugin.json plugins/clock/ClockView.cs plugins/clock/README.md \
  docs/plugins/getting-started.md tests/GlassLedge.Plugins.Tests/FakeWidgetContext.cs \
  tests/GlassLedge.Plugins.Tests/ClockViewTests.cs
git commit -m "feat: make Clock's font size follow the widget Size menu"
```
