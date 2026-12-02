# Clock plugin + chromeless plugin chrome Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Let a plugin opt out of GlassLedge's shared glass card via a new `plugin.json` field, and ship a Clock plugin that uses it to show white time/date text floating directly on the desktop.

**Architecture:** A new `chrome` manifest field (`"glass"` default, `"none"`) flows from `PluginManifestReader` into `PluginManifest`. `PluginWidgetWindow` reads it once at construction to decide the card's geometry (background/border/padding, and therefore window size), always deferring to the existing Windows High Contrast card when HC is on regardless of `chrome`. Colours (including the "white for now" default) flow through the same `WidgetTextBrush`/`WidgetSecondaryTextBrush` resources and `PluginTheme.Bind` mechanism every plugin already uses, so HC and live theme refresh keep working with zero HC-aware code in Clock. Clock itself is a new plugin project modelled on `plugins/search-box`.

**Tech Stack:** .NET 10, WPF (`net10.0-windows`), xUnit, the existing `Sta`/`FakeWidgetContext` test helpers in `tests/GlassLedge.Plugins.Tests`.

**Spec:** `docs/superpowers/specs/2026-12-01-clock-plugin-chromeless-design.md`

## Global Constraints

- `chrome` omitted from `plugin.json` behaves exactly as today (`PluginChrome.Glass`) — every existing `PluginManifestReaderTests` case keeps passing unmodified.
- Windows High Contrast overrides `chrome: "none"` unconditionally: when `SystemParameters.HighContrast` is true, a chrome:none widget renders identically to a glass widget, with no HC-specific code in the plugin itself.
- The card's geometry (background/border/padding/outer window size) for a chrome:none widget is decided once, at construction, from the HC state at that moment; it is not re-evaluated or resized later. Colours and gloss keep refreshing live via the existing `RefreshColor()` path.
- Clock's displayed text is current-culture `DateTime.Now.ToString("t")` (time) and `DateTime.Now.ToString("d")` (date) — not a hard-coded format — updated every minute.
- `apiVersion` is not bumped; this is an additive manifest field, not a change to `IWidgetPlugin`/`IWidgetContext`.
- Search box and folder widgets are unaffected: same tint, gloss, Color/Glossy menu items as today.

## Review Focus

- A brand-new Clock widget added while Windows High Contrast is *already on* must render with the full opaque HC card and legible HC-coloured text immediately, not a transparent/invisible widget — the core accessibility case this whole change exists for. No automated window test exists for this; it's a manual check at the end of Task 2.
- An invalid `"chrome"` value (e.g. `"transparent"`, a typo) must be rejected with a clear parse error, the same way a malformed `"size"` is, rather than silently falling back to `"glass"` or crashing plugin discovery. Covered by a Task 1 test.
- Removing a Clock widget, or turning off Preferences > Allow plugins, must stop its `DispatcherTimer` so it doesn't keep ticking in memory after the widget is gone. Covered by a Task 3 test.
- Adding two or more Clock widgets must give each its own independent timer and text state — `PluginManager` caches one `IWidgetPlugin` instance per plugin id but calls `CreateBody` separately per widget, so nothing should be shared between them. Covered by a Task 3 test.
- Clock must actually be discoverable and loadable end-to-end once shipped (found by `PluginDiscovery`, built and staged correctly, listed in **Add plugin widget**, starts without the "couldn't start" notice). No automated test covers this full pipeline for a newly shipped plugin; it's a manual smoke check at the end of Task 3.

---

## Task 1: `chrome` manifest field (Core)

**Files:**
- Modify: `src/GlassLedge.Core/Models/PluginManifest.cs`
- Modify: `src/GlassLedge.Core/Services/PluginManifestReader.cs`
- Modify: `docs/plugins/manifest.md`
- Test: `tests/GlassLedge.Tests/PluginManifestReaderTests.cs`
- Test: `tests/GlassLedge.Tests/PluginChromeTests.cs` (new)

**Interfaces:**
- Produces: `GlassLedge.Core.Models.PluginChrome` — `public enum PluginChrome { Glass, None }`.
- Produces: `GlassLedge.Core.Models.PluginChromeExtensions.IsChromeless(this PluginChrome chrome, bool highContrast)` — `public static bool`, `true` only when `chrome == PluginChrome.None && !highContrast`. Task 2 calls this from `PluginWidgetWindow`.
- Produces: `PluginManifest.Chrome` — new `PluginChrome` property, last positional parameter, default `PluginChrome.Glass` (so the two existing `new PluginManifest(...)` call sites in `tests/GlassLedge.AppTests/PluginHostTests.cs` keep compiling unchanged).

- [ ] **Step 1: Write the failing tests for `IsChromeless`**

```csharp
// tests/GlassLedge.Tests/PluginChromeTests.cs
using GlassLedge.Core.Models;

namespace GlassLedge.Tests;

public sealed class PluginChromeTests
{
    [Theory]
    [InlineData(PluginChrome.Glass, false, false)]
    [InlineData(PluginChrome.Glass, true, false)]
    [InlineData(PluginChrome.None, false, true)]
    [InlineData(PluginChrome.None, true, false)]
    public void IsChromeless_IsTrueOnlyForNoneChromeWithoutHighContrast(
        PluginChrome chrome, bool highContrast, bool expected)
    {
        Assert.Equal(expected, chrome.IsChromeless(highContrast));
    }
}
```

- [ ] **Step 2: Run it, confirm it fails to compile** (`PluginChrome` doesn't exist yet)

Run: `dotnet test tests/GlassLedge.Tests -c Debug --filter PluginChromeTests`
Expected: build error, `PluginChrome` not found.

- [ ] **Step 3: Add `PluginChrome` and `IsChromeless` to `PluginManifest.cs`**

Add above the `PluginSize` record:

```csharp
/// <summary>Whether a plugin widget sits in GlassLedge's glass card, or draws directly on the desktop.</summary>
public enum PluginChrome
{
    /// <summary>The normal card: tint, border, gloss. The default.</summary>
    Glass,

    /// <summary>No card at all outside Windows High Contrast, which always wins — see <see cref="PluginChromeExtensions.IsChromeless"/>.</summary>
    None,
}

/// <summary>Where GlassLedge decides whether a <see cref="PluginChrome"/> choice actually removes the card.</summary>
public static class PluginChromeExtensions
{
    /// <summary>
    /// True only for <see cref="PluginChrome.None"/> while Windows High Contrast is off. High Contrast
    /// always overrides a plugin's chrome choice, the same way it overrides every widget's custom colour.
    /// </summary>
    public static bool IsChromeless(this PluginChrome chrome, bool highContrast) =>
        chrome == PluginChrome.None && !highContrast;
}
```

Add `PluginChrome Chrome = PluginChrome.Glass` as the last parameter of the `PluginManifest` record, with a `<param>` doc comment next to `Size`'s.

- [ ] **Step 4: Run the test again, confirm it passes**

Run: `dotnet test tests/GlassLedge.Tests -c Debug --filter PluginChromeTests`
Expected: PASS (4 theory cases).

- [ ] **Step 5: Write the failing `PluginManifestReader` tests**

Add to `tests/GlassLedge.Tests/PluginManifestReaderTests.cs`:

```csharp
[Fact]
public void Parse_DefaultsChromeToGlass()
{
    var result = PluginManifestReader.Parse(Valid);

    Assert.True(result.IsValid);
    Assert.Equal(PluginChrome.Glass, result.Manifest!.Chrome);
}

[Fact]
public void Parse_AcceptsChromeNone()
{
    var json = Valid.Replace("\"entryType\": \"A.B.C\"", "\"entryType\": \"A.B.C\", \"chrome\": \"none\"");

    var result = PluginManifestReader.Parse(json);

    Assert.True(result.IsValid, string.Join(" ", result.Errors));
    Assert.Equal(PluginChrome.None, result.Manifest!.Chrome);
}

[Fact]
public void Parse_RejectsAnInvalidChromeValue()
{
    var json = Valid.Replace("\"entryType\": \"A.B.C\"", "\"entryType\": \"A.B.C\", \"chrome\": \"bogus\"");

    var result = PluginManifestReader.Parse(json);

    Assert.False(result.IsValid);
    Assert.Contains(result.Errors, error => error.Contains("\"chrome\""));
}
```

(Add `using GlassLedge.Core.Models;` at the top of the file if not already present.)

- [ ] **Step 6: Run them, confirm they fail** (`"chrome"` isn't read yet, so `Parse_AcceptsChromeNone` sees `PluginChrome.Glass`; `Parse_RejectsAnInvalidChromeValue` sees `IsValid == true`)

Run: `dotnet test tests/GlassLedge.Tests -c Debug --filter PluginManifestReaderTests`
Expected: the two new facts FAIL; everything else still passes.

- [ ] **Step 7: Implement `ReadChrome` in `PluginManifestReader.cs` and wire it in**

```csharp
private static PluginChrome ReadChrome(JsonElement root, List<string> errors)
{
    if (!root.TryGetProperty("chrome", out var element) || element.ValueKind == JsonValueKind.Null)
    {
        return PluginChrome.Glass;
    }

    if (element.ValueKind == JsonValueKind.String)
    {
        switch (element.GetString())
        {
            case "glass": return PluginChrome.Glass;
            case "none": return PluginChrome.None;
        }
    }

    errors.Add("\"chrome\" must be \"glass\" or \"none\".");
    return PluginChrome.Glass;
}
```

In `Parse`, after `var size = ReadSize(root, errors);` add `var chrome = ReadChrome(root, errors);`, and add `chrome` as the last argument to the `new PluginManifest(...)` call at the bottom of the method.

- [ ] **Step 8: Run all of `GlassLedge.Tests`, confirm everything passes**

Run: `dotnet test tests/GlassLedge.Tests -c Debug`
Expected: PASS, including every pre-existing `PluginManifestReaderTests` case.

- [ ] **Step 9: Document `chrome` in `docs/plugins/manifest.md`**

Add a `chrome` row to the field table, right after `size`: not required, `"glass"` (default) or `"none"`; `"none"` removes the tint, border and gloss outside Windows High Contrast, which always keeps the normal card. Add one sentence after the table pointing at the Clock plugin (`plugins/clock`) as the example — this plugin lands in Task 3, so the link is forward-looking but valid by the time this plan is done.

- [ ] **Step 10: Commit**

```bash
git add src/GlassLedge.Core/Models/PluginManifest.cs src/GlassLedge.Core/Services/PluginManifestReader.cs \
  tests/GlassLedge.Tests/PluginManifestReaderTests.cs tests/GlassLedge.Tests/PluginChromeTests.cs \
  docs/plugins/manifest.md
git commit -m "feat: add an opt-in chrome:none manifest field for plugins"
```

---

## Task 2: Chromeless rendering in `PluginWidgetWindow`

**Files:**
- Modify: `src/GlassLedge.App/PluginWidgetWindow.xaml`
- Modify: `src/GlassLedge.App/PluginWidgetWindow.xaml.cs`
- Modify: `docs/plugins/theming.md`

**Interfaces:**
- Consumes: `PluginChrome`, `PluginChromeExtensions.IsChromeless(bool)` from Task 1.
- Produces: no new public surface — this task only changes `PluginWidgetWindow`'s own rendering. Task 3's Clock plugin relies on its *behaviour* (a `chrome: "none"` manifest producing a chromeless, HC-correct widget), not on any new type here.

There is no existing automated test infrastructure for `PluginWidgetWindow` (confirmed: nothing under `tests/` references it today), and building one is out of scope for this plan — verification here is build + the manual checks below, per the design doc's own documented gap.

- [ ] **Step 1: Give the "Color…" menu item a name**

In `PluginWidgetWindow.xaml`, add `x:Name="ColorMenuItem"` to the `<MenuItem Header="Color…" Click="Color_Click" />` element.

- [ ] **Step 2: Rename the chrome-inset constant and compute it from `IsChromeless`**

In `PluginWidgetWindow.xaml.cs`:

- Rename `private const double Chrome = 24;` to `private const double GlassInset = 24;` (avoids clashing with the new `Manifest.Chrome` property), updating its doc comment to note it's added only when the widget actually has a card.
- Add a private property: `private bool IsChromeless => Manifest.Chrome.IsChromeless(SystemParameters.HighContrast);`
- In the constructor, replace:
  ```csharp
  Width = size.Width + Chrome;
  Height = size.Height + Chrome;
  ```
  with:
  ```csharp
  var chromeInset = IsChromeless ? 0 : GlassInset;
  Width = size.Width + chromeInset;
  Height = size.Height + chromeInset;
  ```
  (This runs once, at construction, per the Global Constraints above — it is deliberately not recomputed later.)

- [ ] **Step 3: Add `ApplyChrome()` and call it from the constructor**

```csharp
/// <summary>
/// Decided once, at construction: a chrome:none widget gets no card outside High Contrast (Transparent
/// background, no border, no padding) and its Color/Glossy menu items hidden — both would be no-ops.
/// Under High Contrast it is left exactly as a glass widget: this method does nothing in that case.
/// </summary>
private void ApplyChrome()
{
    if (Manifest.Chrome == PluginChrome.None)
    {
        ColorMenuItem.Visibility = Visibility.Collapsed;
        GlossItem.Visibility = Visibility.Collapsed;
    }

    if (!IsChromeless)
    {
        return;
    }

    Card.Background = Brushes.Transparent;
    Card.BorderThickness = new Thickness(0);
    Card.Padding = new Thickness(0);
}
```

Call `ApplyChrome();` in the constructor immediately before the existing `ApplyColor(SavedColor);` call.

- [ ] **Step 4: Short-circuit `ApplyColor` for the chromeless case**

At the top of `ApplyColor(uint? argb)`, before its existing body:

```csharp
if (IsChromeless)
{
    Resources[WidgetTheme.TextBrushKey] = WidgetTheme.ToBrush(0xFFFFFFFFu);
    Resources[WidgetTheme.SecondaryTextBrushKey] = WidgetTheme.ToBrush(0xCCFFFFFFu);
    return;
}
```

Leave the rest of `ApplyColor` untouched. Because this re-runs from `RefreshColor()`, re-evaluating `IsChromeless` against the *current* `SystemParameters.HighContrast` each time, turning High Contrast on later makes this branch stop applying and the existing HC-aware body below take over automatically — no HC-specific code needed here beyond what already exists.

- [ ] **Step 5: Suppress gloss for chrome:none outside High Contrast**

Change `ApplyGloss` to:

```csharp
private void ApplyGloss() =>
    Gloss.Visibility = Settings.GlossEnabled && !SystemParameters.HighContrast && Manifest.Chrome != PluginChrome.None
        ? Visibility.Visible : Visibility.Collapsed;
```

This reads as "show gloss when enabled, not in High Contrast, **and the widget has a card at all**." `Manifest.Chrome != PluginChrome.None` is true for every existing (glass) plugin, so this preserves today's exact behaviour for Search box; it only ever turns gloss off for a `chrome: "none"` plugin.

- [ ] **Step 6: Build**

Run: `dotnet build src/GlassLedge.App/GlassLedge.App.csproj -c Debug`
Expected: builds with no errors or new warnings.

- [ ] **Step 7: Document the exception in `docs/plugins/theming.md`**

Add one line next to the "colours only through `PluginTheme`" rule: a `chrome: "none"` plugin still follows this rule — it's how GlassLedge keeps it High-Contrast-correct with no extra code in the plugin.

- [ ] **Step 8: Manual check — High Contrast, before Clock exists**

Run the app with Search box (the only plugin available so far). Turn Windows High Contrast on and off (Settings > Accessibility > Contrast themes) with a Search box widget on the desktop; confirm its card and colours still look exactly as before (this task shouldn't change Search box's appearance at all, since its manifest has no `chrome` field and defaults to `Glass`).

- [ ] **Step 9: Commit**

```bash
git add src/GlassLedge.App/PluginWidgetWindow.xaml src/GlassLedge.App/PluginWidgetWindow.xaml.cs docs/plugins/theming.md
git commit -m "feat: render chrome:none plugin widgets without the glass card"
```

---

## Task 3: Clock plugin

**Files:**
- Create: `plugins/clock/plugin.json`
- Create: `plugins/clock/Clock.csproj`
- Create: `plugins/clock/ClockPlugin.cs`
- Create: `plugins/clock/ClockView.cs`
- Create: `plugins/clock/README.md`
- Modify: `plugins/README.md`
- Modify: `docs/plugins/getting-started.md`
- Modify: `src/GlassLedge.App/GlassLedge.App.csproj`
- Modify: `GlassLedge.slnx`
- Modify: `tests/GlassLedge.Plugins.Tests/GlassLedge.Plugins.Tests.csproj`
- Test: `tests/GlassLedge.Plugins.Tests/ClockViewTests.cs` (new)

**Interfaces:**
- Consumes: `IWidgetPlugin`, `IWidgetContext`, `PluginTheme` (`GlassLedge.PluginApi`); `chrome: "none"` from Tasks 1–2; `Sta.Run`, `FakeWidgetContext` (`tests/GlassLedge.Plugins.Tests`).
- Produces: `GlassLedge.Plugins.Clock.ClockPlugin` (`entryType` in `plugin.json`); `GlassLedge.Plugins.Clock.ClockView : StackPanel` with `internal TextBlock TimeText`, `internal TextBlock DateText`, `internal DispatcherTimer Timer`, `internal void Refresh()`. Nothing outside this task consumes these.

- [ ] **Step 1: Scaffold the plugin project**

Create `plugins/clock/plugin.json`:

```json
{
  "id": "clock",
  "name": "Clock",
  "version": "1.0.0",
  "description": "The time and date, right on the desktop.",
  "author": "dah007",
  "apiVersion": 1,
  "entry": "Clock.dll",
  "entryType": "GlassLedge.Plugins.Clock.ClockPlugin",
  "size": { "width": 220, "height": 70 },
  "chrome": "none"
}
```

Create `plugins/clock/Clock.csproj`, copied from `plugins/search-box/SearchBox.csproj` with: `AssemblyName` = `Clock`, `RootNamespace` = `GlassLedge.Plugins.Clock`, `Description` updated, and the `StageForGlassLedge` target's file list and destination changed to `Clock.dll`/`Clock.deps.json`/`Clock.xml` and `artifacts\plugins\$(Configuration)\clock\`.

- [ ] **Step 2: Write the failing view tests**

Create `tests/GlassLedge.Plugins.Tests/ClockViewTests.cs`:

```csharp
using GlassLedge.Plugins.Clock;

namespace GlassLedge.Plugins.Tests;

public sealed class ClockViewTests
{
    [Fact]
    public void Refresh_ShowsTheCurrentTimeAndDate()
    {
        Sta.Run(() =>
        {
            var view = new ClockView(new FakeWidgetContext());

            view.Refresh();

            Assert.Equal(DateTime.Now.ToString("t"), view.TimeText.Text);
            Assert.Equal(DateTime.Now.ToString("d"), view.DateText.Text);
        });
    }

    [Fact]
    public void Closed_StopsTheTimer()
    {
        Sta.Run(() =>
        {
            var context = new FakeWidgetContext();
            var view = new ClockView(context);

            context.RaiseClosed();

            Assert.False(view.Timer.IsEnabled);
        });
    }

    [Fact]
    public void EachWidget_HasItsOwnTimer()
    {
        Sta.Run(() =>
        {
            var contextA = new FakeWidgetContext();
            var contextB = new FakeWidgetContext();
            var a = new ClockView(contextA);
            var b = new ClockView(contextB);

            contextA.RaiseClosed();

            Assert.False(a.Timer.IsEnabled);
            Assert.True(b.Timer.IsEnabled);
        });
    }

    [Fact]
    public void ThePlugin_BuildsAClockView()
    {
        Sta.Run(() =>
        {
            var plugin = new ClockPlugin();

            var body = plugin.CreateBody(new FakeWidgetContext());

            Assert.IsType<ClockView>(body);
        });
    }
}
```

- [ ] **Step 3: Add the test project reference and confirm the tests fail to compile**

Add to `tests/GlassLedge.Plugins.Tests/GlassLedge.Plugins.Tests.csproj`, beside the Search box line:

```xml
<ProjectReference Include="..\..\plugins\clock\Clock.csproj" />
```

Run: `dotnet test tests/GlassLedge.Plugins.Tests -c Debug --filter ClockViewTests`
Expected: build error — `GlassLedge.Plugins.Clock` doesn't exist yet.

- [ ] **Step 4: Implement `ClockPlugin.cs`**

```csharp
using System.Windows;
using GlassLedge.PluginApi;

namespace GlassLedge.Plugins.Clock;

/// <summary>The plugin's entry point. See <see cref="ClockView"/> for the widget's contents.</summary>
public sealed class ClockPlugin : IWidgetPlugin
{
    /// <inheritdoc />
    public FrameworkElement CreateBody(IWidgetContext context) => new ClockView(context);
}
```

- [ ] **Step 5: Implement `ClockView.cs`**

```csharp
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using GlassLedge.PluginApi;

namespace GlassLedge.Plugins.Clock;

/// <summary>
/// The time and date, stacked and centred. Ships with <c>chrome: "none"</c> in plugin.json, so GlassLedge
/// draws no card around it outside Windows High Contrast — see docs/plugins/manifest.md. The drop shadow
/// behind the text is what keeps it readable over a light wallpaper with no card behind it, the same reason
/// a desktop icon's caption has one.
/// </summary>
internal sealed class ClockView : StackPanel
{
    private readonly DispatcherTimer _timer;

    internal ClockView(IWidgetContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        HorizontalAlignment = HorizontalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Center;
        Effect = new DropShadowEffect { Color = Colors.Black, Opacity = 0.6, BlurRadius = 6, ShadowDepth = 1 };

        TimeText = new TextBlock { FontSize = 24, HorizontalAlignment = HorizontalAlignment.Center };
        PluginTheme.Bind(TimeText, TextBlock.ForegroundProperty, PluginTheme.Text);
        Children.Add(TimeText);

        DateText = new TextBlock { FontSize = 14, HorizontalAlignment = HorizontalAlignment.Center };
        PluginTheme.Bind(DateText, TextBlock.ForegroundProperty, PluginTheme.SecondaryText);
        Children.Add(DateText);

        Refresh();

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        _timer.Tick += (_, _) => Refresh();
        _timer.Start();
        context.Closed += (_, _) => _timer.Stop();
    }

    internal TextBlock TimeText { get; }

    internal TextBlock DateText { get; }

    internal DispatcherTimer Timer => _timer;

    /// <summary>Re-reads the current time and date. Called on every tick, and once up front.</summary>
    internal void Refresh()
    {
        var now = DateTime.Now;
        TimeText.Text = now.ToString("t");
        DateText.Text = now.ToString("d");
        AutomationProperties.SetName(this, $"Clock, {TimeText.Text}, {DateText.Text}");
    }
}
```

- [ ] **Step 6: Run the tests, confirm they pass**

Run: `dotnet test tests/GlassLedge.Plugins.Tests -c Debug --filter ClockViewTests`
Expected: PASS, all four facts.

- [ ] **Step 7: Ship it with the app**

Add to `src/GlassLedge.App/GlassLedge.App.csproj`, beside the Search box line:

```xml
<ProjectReference Include="..\..\plugins\clock\Clock.csproj" ReferenceOutputAssembly="false" />
```

Add to `GlassLedge.slnx`, beside the Search box line:

```xml
<Project Path="plugins/clock/Clock.csproj" />
```

- [ ] **Step 8: Write `plugins/clock/README.md`**

Cover: what it is (a transparent clock/date widget, `chrome: "none"`); why it needs no card (links to `docs/plugins/manifest.md`'s `chrome` section); how to change the font sizes, tick interval, date format, or drop-shadow parameters, each pointing at the exact line in `ClockView.cs`. Model its structure on `plugins/search-box/README.md`.

- [ ] **Step 9: Add Clock to `plugins/README.md`'s table**

Add a row: `[\`clock\`](clock/README.md) | A transparent clock and date, with no glass card.`

- [ ] **Step 10: Add the chrome:none callout to `docs/plugins/getting-started.md`**

After step 3 ("Write the plugin class"), add a short paragraph: if your widget shouldn't sit in the glass card at all, see the Clock plugin (`plugins/clock`) and the `chrome` field in `manifest.md`.

- [ ] **Step 11: Build everything and run the full test suite**

Run: `dotnet build GlassLedge.slnx -c Debug`
Expected: builds with no errors.

Run: `dotnet test tests/GlassLedge.Tests tests/GlassLedge.Plugins.Tests tests/GlassLedge.AppTests -c Debug`
Expected: PASS, including every test from Tasks 1–3.

- [ ] **Step 12: Manual smoke check — Clock, end to end**

Run the app (built Debug output, so Clock is already staged beside the exe). Turn on Preferences > Allow plugins. Right-click > **Add plugin widget** and confirm **Clock** is listed. Add it: confirm white time/date text appears directly on the desktop with no card or border behind it, and it's draggable, removable, and layers like any other widget. Wait past a minute boundary (or change the system clock) and confirm the text updates. Turn Windows High Contrast on: confirm Clock switches to the same opaque system-coloured card Search box gets. Turn it off again: confirm Clock goes back to no card.

- [ ] **Step 13: Commit**

```bash
git add plugins/clock tests/GlassLedge.Plugins.Tests/ClockViewTests.cs tests/GlassLedge.Plugins.Tests/GlassLedge.Plugins.Tests.csproj \
  src/GlassLedge.App/GlassLedge.App.csproj GlassLedge.slnx plugins/README.md docs/plugins/getting-started.md
git commit -m "feat: add the Clock plugin"
```
