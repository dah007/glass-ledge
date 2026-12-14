# Pane Roundness (Global) Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Let a person control how rounded every pane's corners are, globally, from a new slider + numeric box on the Manager window's General page, applied live with no restart.

**Architecture:** A new `PaneRoundness` static helper in `GlassLedge.Core` owns the valid range (0–40), clamping, and the inset math for the glass layers. `AppSettings.PaneCornerRadius` persists the chosen value. `FolderWindow` and `PluginWidgetWindow` each expose a `CornerRadius`/`InnerCornerRadius` dependency property that their XAML already binds to (replacing today's hardcoded `22`/`20`), set from settings at construction and pushed live by a new `App.SetPaneCornerRadius(double)`, mirroring the existing `SetOpenFoldersInPane` / `RefreshWidgetColors` pattern. The Manager's slider and textbox stay in sync with each other and call that same method — no per-pane override yet, but `ApplyCornerRadius(double)` takes a plain value rather than reading global settings itself, so a future override only has to compute `pane.Override ?? global` and call the same method.

**Tech Stack:** .NET 10 / WPF (`net10.0-windows`), xUnit.

**Spec:** This plan's own Architecture section above and the conversation it came from (no separate spec file was written; the feature is small enough that the short design was agreed in chat).

## Global Constraints

- Valid range is 0–40 inclusive; default is 22 (today's fixed radius, unchanged).
- The glass/gloss inner layers stay inset from the card's outer radius by the card's border thickness (2), the same relationship today's hardcoded `22`/`20` already has.
- Applies immediately to every open pane, no restart — same as every other General-page setting.
- UI text says "pane"; code (`CornerRadius`, `PaneCornerRadius`, etc.) may say either, per this repo's "pane in the UI, widget in code" convention — "pane" is fine here since there's no plugin-facing API involved.
- No per-pane override in this plan — `ApplyCornerRadius(double)` must stay a plain setter so that work can bolt on later without changing this plan's code.
- Default unit-test command for verification: `dotnet test --filter "Category!=Smoke&Category!=E2E"`.

## Review Focus

- Typing non-numeric or empty text into the roundness box and committing it (Enter / losing focus) should revert to the last valid value, not save garbage or throw.
- Pasting or committing a number outside 0–40 (e.g. `999`, `-5`) should clamp to the nearest bound, not get rejected outright or silently do nothing.
- An older `settings.json` saved before this feature (no `PaneCornerRadius` key) should load with the 22 default, not 0.
- The glass layers' inset radius must never go negative when the outer radius is 0 or 1 (inset is 2).
- Saving and reloading a non-default roundness value (e.g. 7) must round-trip exactly through the settings file.

---

## Task 1: `PaneRoundness` core helper

**Files:**
- Create: `src/GlassLedge.Core/Services/PaneRoundness.cs`
- Test: `tests/GlassLedge.Tests/PaneRoundnessTests.cs`

**Interfaces:**
- Produces: `GlassLedge.Core.Services.PaneRoundness` with
  - `public const double Min = 0;`
  - `public const double Max = 40;`
  - `public const double BorderInset = 2;`
  - `public static double Clamp(double value)`
  - `public static double Inset(double outerRadius, double inset)`
  - `public static bool TryParse(string? text, out double value)` — parses with `double.TryParse` (invariant culture); on success, clamps via `Clamp` and returns `true`; on failure, `value = 0` and returns `false`.

- [ ] **Step 1: Write the failing tests**

```csharp
namespace GlassLedge.Tests;

public sealed class PaneRoundnessTests
{
    [Theory]
    [InlineData(-5, 0)]
    [InlineData(0, 0)]
    [InlineData(22, 22)]
    [InlineData(40, 40)]
    [InlineData(999, 40)]
    public void Clamp_KeepsValueWithinZeroToForty(double input, double expected) =>
        Assert.Equal(expected, PaneRoundness.Clamp(input));

    [Theory]
    [InlineData(22, 2, 20)]
    [InlineData(0, 2, 0)]
    [InlineData(1, 2, 0)]
    [InlineData(40, 2, 38)]
    public void Inset_NeverGoesNegative(double outer, double inset, double expected) =>
        Assert.Equal(expected, PaneRoundness.Inset(outer, inset));

    [Theory]
    [InlineData("22", true, 22)]
    [InlineData("0", true, 0)]
    [InlineData("999", true, 40)]
    [InlineData("-5", true, 0)]
    [InlineData("", false, 0)]
    [InlineData("abc", false, 0)]
    [InlineData(null, false, 0)]
    public void TryParse_ClampsValidNumbersAndRejectsNonNumbers(string? text, bool expectedResult, double expectedValue)
    {
        var result = PaneRoundness.TryParse(text, out var value);
        Assert.Equal(expectedResult, result);
        Assert.Equal(expectedValue, value);
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests\GlassLedge.Tests --filter "FullyQualifiedName~PaneRoundnessTests"`
Expected: FAIL (build error — `PaneRoundness` doesn't exist yet)

- [ ] **Step 3: Implement `PaneRoundness` in `src/GlassLedge.Core/Services/PaneRoundness.cs`**

File-scoped namespace `GlassLedge.Core.Services`, XML doc comments on the type and each member (per this repo's density), `Clamp` via `Math.Clamp`, `Inset` via `Math.Max(0, outerRadius - inset)`, `TryParse` via `double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed)` then `value = Clamp(parsed)`.

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test tests\GlassLedge.Tests --filter "FullyQualifiedName~PaneRoundnessTests"`
Expected: PASS

- [ ] **Step 5: Commit**

```bash
git add src/GlassLedge.Core/Services/PaneRoundness.cs tests/GlassLedge.Tests/PaneRoundnessTests.cs
git commit -m "feat: add PaneRoundness range/clamp/inset helper"
```

---

## Task 2: `AppSettings.PaneCornerRadius`

**Files:**
- Modify: `src/GlassLedge.Core/Models/AppSettings.cs`
- Test: `tests/GlassLedge.Tests/PaneCornerRadiusSettingsTests.cs`

**Interfaces:**
- Consumes: nothing new (plain `double` property; no dependency on Task 1).
- Produces: `GlassLedge.Core.Models.AppSettings.PaneCornerRadius` (`double`, default `22`).

- [ ] **Step 1: Write the failing tests**

```csharp
using GlassLedge.Core.Models;
using GlassLedge.Core.Services;
using GlassLedge.TestSupport;

namespace GlassLedge.Tests;

public sealed class PaneCornerRadiusSettingsTests
{
    [Fact]
    public void NewAppSettings_DefaultsPaneCornerRadiusToTwentyTwo() =>
        Assert.Equal(22, new AppSettings().PaneCornerRadius);

    [Fact]
    public void PaneCornerRadius_RoundTripsThroughTheSettingsFile()
    {
        using var temp = new TempDirectory();
        var store = new JsonSettingsStore(temp.Combine("settings.json"));

        store.Save(new AppSettings { PaneCornerRadius = 7 });

        Assert.Equal(7, store.Load().PaneCornerRadius);
    }

    [Fact]
    public void PaneCornerRadius_DefaultsToTwentyTwo_WhenMissingFromAnOlderSettingsFile()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("settings.json");
        File.WriteAllText(path, "{\"SchemaVersion\":1}");
        var store = new JsonSettingsStore(path);

        Assert.Equal(22, store.Load().PaneCornerRadius);
    }
}
```

- [ ] **Step 2: Run the tests to verify they fail**

Run: `dotnet test tests\GlassLedge.Tests --filter "FullyQualifiedName~PaneCornerRadiusSettingsTests"`
Expected: FAIL (build error — `PaneCornerRadius` doesn't exist yet)

- [ ] **Step 3: Add `PaneCornerRadius` to `AppSettings`**

In `src/GlassLedge.Core/Models/AppSettings.cs`, add `public double PaneCornerRadius { get; set; } = 22;` with an XML doc comment ("General page: how rounded every pane's corners are, 0–40.") next to the other General-page fields (`OpenFoldersInPane`, `AllowPlugins`).

- [ ] **Step 4: Run the tests to verify they pass**

Run: `dotnet test tests\GlassLedge.Tests --filter "FullyQualifiedName~PaneCornerRadiusSettingsTests"`
Expected: PASS

- [ ] **Step 5: Commit**

```bash
git add src/GlassLedge.Core/Models/AppSettings.cs tests/GlassLedge.Tests/PaneCornerRadiusSettingsTests.cs
git commit -m "feat: persist PaneCornerRadius in AppSettings"
```

---

## Task 3: `FolderWindow` corner radius

**Files:**
- Modify: `src/GlassLedge.App/FolderWindow.xaml:70-71` (Card), `:118-120` (3 Gloss borders), `:231` (GlossRim)
- Modify: `src/GlassLedge.App/FolderWindow.xaml.cs:22-30` (DP block), `:63-64` (constructor), near `:668` (`ApplyGloss`)

**Interfaces:**
- Consumes: `GlassLedge.Core.Services.PaneRoundness.Inset` (Task 1).
- Produces: `FolderWindow.CornerRadius` (`System.Windows.CornerRadius` DP, default `new CornerRadius(22)`), `FolderWindow.InnerCornerRadius` (`System.Windows.CornerRadius` DP, default `new CornerRadius(20)`), `internal void ApplyCornerRadius(double radius)`.

No new automated test here — constructing a real `FolderWindow` needs a live WPF window, which this codebase doesn't do in unit tests (only `GlassLedge.Smoke`/`GlassLedge.E2E` construct real windows). The math this task adds is already covered by Task 1's `PaneRoundness.Inset` tests; this task only wires it to two dependency properties and two XAML bindings.

- [ ] **Step 1: Add the two dependency properties to `FolderWindow`**

In `FolderWindow.xaml.cs`, beside the existing `GridColumnsProperty`/`IsGlossyProperty` block:

```csharp
public static readonly DependencyProperty CornerRadiusProperty = DependencyProperty.Register(
    nameof(CornerRadius), typeof(CornerRadius), typeof(FolderWindow), new PropertyMetadata(new CornerRadius(22)));

public static readonly DependencyProperty InnerCornerRadiusProperty = DependencyProperty.Register(
    nameof(InnerCornerRadius), typeof(CornerRadius), typeof(FolderWindow), new PropertyMetadata(new CornerRadius(20)));
```

with CLR wrapper properties `CornerRadius` and `InnerCornerRadius` (get/set via `GetValue`/`SetValue`), next to `IsGlossy`.

- [ ] **Step 2: Add `ApplyCornerRadius` and call it from the constructor**

```csharp
internal void ApplyCornerRadius(double radius)
{
    CornerRadius = new CornerRadius(radius);
    InnerCornerRadius = new CornerRadius(PaneRoundness.Inset(radius, PaneRoundness.BorderInset));
}
```

Place it beside `ApplyGloss`. In the constructor, add `ApplyCornerRadius(_host.Settings.PaneCornerRadius);` right after `ApplyGloss();` (before `LoadFolder();`).

- [ ] **Step 3: Bind the XAML to the new properties**

In `FolderWindow.xaml`, replace these literal `CornerRadius` values with bindings to the window's new properties:

| Element | Line | Literal today | Binds to |
| --- | --- | --- | --- |
| `Card` | 71 | `22` | `CornerRadius` |
| `GlossRim` | 231 | `22` | `CornerRadius` (it sits on the card's own outer edge, not inset) |
| The 3 Gloss-layer borders | 118–120 | `20` | `InnerCornerRadius` |

Each becomes `CornerRadius="{Binding CornerRadius, RelativeSource={RelativeSource AncestorType=Window}}"` or the `InnerCornerRadius` equivalent. Leave every other `CornerRadius` in this file (the tile icons, the rename box, `CardFocusVisual`) untouched — they're independent small chrome, not part of the pane's own roundness.

- [ ] **Step 4: Build and run the filtered unit tests to confirm nothing broke**

Run: `dotnet build && dotnet test --filter "Category!=Smoke&Category!=E2E"`
Expected: build succeeds, all tests still PASS

- [ ] **Step 5: Commit**

```bash
git add src/GlassLedge.App/FolderWindow.xaml src/GlassLedge.App/FolderWindow.xaml.cs
git commit -m "feat: make FolderWindow's corner radius settable"
```

---

## Task 4: `PluginWidgetWindow` corner radius

**Files:**
- Modify: `src/GlassLedge.App/PluginWidgetWindow.xaml:18` (Card), `:52-54` (3 Gloss borders)
- Modify: `src/GlassLedge.App/PluginWidgetWindow.xaml.cs` (DP block near top of class), `:72-73` (constructor), near `:222` (`ApplyGloss`)

**Interfaces:**
- Consumes: `GlassLedge.Core.Services.PaneRoundness.Inset` (Task 1).
- Produces: `PluginWidgetWindow.CornerRadius`, `PluginWidgetWindow.InnerCornerRadius` (same shape as Task 3), `internal void ApplyCornerRadius(double radius)`.

Same testing note as Task 3: no real window is constructed in unit tests; the math is already covered by Task 1.

- [ ] **Step 1: Add the two dependency properties to `PluginWidgetWindow`**

Same declarations as Task 3's Step 1, but `typeof(PluginWidgetWindow)` as the owner type.

- [ ] **Step 2: Add `ApplyCornerRadius` and call it from the constructor**

Identical body to Task 3's Step 2. Add the call in the constructor right after `ApplyGloss();` (the last line of the constructor).

- [ ] **Step 3: Bind the XAML to the new properties**

`Card`'s `CornerRadius="22"` (line 18) becomes a binding to `CornerRadius`; the three Gloss-layer borders' `CornerRadius="20"` (lines 52–54) become bindings to `InnerCornerRadius`. This window has no separate `GlossRim`.

- [ ] **Step 4: Build and run the filtered unit tests to confirm nothing broke**

Run: `dotnet build && dotnet test --filter "Category!=Smoke&Category!=E2E"`
Expected: build succeeds, all tests still PASS

- [ ] **Step 5: Commit**

```bash
git add src/GlassLedge.App/PluginWidgetWindow.xaml src/GlassLedge.App/PluginWidgetWindow.xaml.cs
git commit -m "feat: make PluginWidgetWindow's corner radius settable"
```

---

## Task 5: `App.SetPaneCornerRadius`

**Files:**
- Modify: `src/GlassLedge.App/App.xaml.cs` (near `SetOpenFoldersInPane`/`SetAllowPlugins`, around line 227–240; and near `RefreshWidgetColors`, around line 256)

**Interfaces:**
- Consumes: `AppSettings.PaneCornerRadius` (Task 2), `PaneRoundness.Clamp` (Task 1), `FolderWindow.ApplyCornerRadius` (Task 3), `PluginWidgetWindow.ApplyCornerRadius` via `Plugins.Windows` (Task 4).
- Produces: `internal void SetPaneCornerRadius(double value)`.

No new automated test — `App` derives from `System.Windows.Application` and nothing in this codebase constructs one in a unit test (same reason `SetOpenFoldersInPane` has none). This method is thin glue over code already covered elsewhere; it's exercised by the Smoke/E2E suite once the Manager UI (Task 6) can reach it.

- [ ] **Step 1: Add `SetPaneCornerRadius`**

```csharp
/// <summary>General > Pane roundness. Applies at once to every open pane, no restart.</summary>
internal void SetPaneCornerRadius(double value)
{
    var clamped = PaneRoundness.Clamp(value);
    _settings.PaneCornerRadius = clamped;
    SaveSettings();

    foreach (var widget in _widgets)
    {
        widget.ApplyCornerRadius(clamped);
    }

    foreach (var plugin in Plugins.Windows)
    {
        plugin.ApplyCornerRadius(clamped);
    }
}
```

Place it beside `SetAllowPlugins`.

- [ ] **Step 2: Build and run the filtered unit tests to confirm nothing broke**

Run: `dotnet build && dotnet test --filter "Category!=Smoke&Category!=E2E"`
Expected: build succeeds, all tests still PASS

- [ ] **Step 3: Commit**

```bash
git add src/GlassLedge.App/App.xaml.cs
git commit -m "feat: push pane roundness changes to every open pane"
```

---

## Task 6: Manager window UI

**Files:**
- Modify: `src/GlassLedge.App/ManagerWindow.xaml` (General page, insert a new card after the switches card that ends at line 536, before the plugin-warning Border at line 539)
- Modify: `src/GlassLedge.App/ManagerWindow.xaml.cs:424-437` (`LoadGeneral`), and append new handlers after `PluginsSwitch_Click` (around line 465)

**Interfaces:**
- Consumes: `App.Settings.PaneCornerRadius`, `App.SetPaneCornerRadius(double)` (Task 5), `PaneRoundness.TryParse`/`Clamp`/`Min`/`Max` (Task 1).
- Produces: named elements `RoundnessSlider` (`Slider`) and `RoundnessBox` (`TextBox`) on the General page.

- [ ] **Step 1: Add the XAML section**

Insert into `ManagerWindow.xaml`'s General page, right after the switches card's closing `</Border>` (line 536) and before the `<!-- Plugins run code... -->` comment (line 538):

```xml
<Border Margin="0,12,0,0" Style="{StaticResource CardStyle}" Padding="16,14">
    <StackPanel>
        <TextBlock Text="Pane roundness" Style="{StaticResource RowTitleStyle}" />
        <TextBlock Margin="0,2,0,12"
                   Style="{StaticResource RowDetailStyle}"
                   Text="How rounded every pane's corners are, from square to fully rounded." />
        <DockPanel>
            <TextBox x:Name="RoundnessBox"
                     DockPanel.Dock="Right"
                     Width="56"
                     Margin="12,0,0,0"
                     VerticalAlignment="Center"
                     TextAlignment="Center"
                     AutomationProperties.Name="Pane roundness value"
                     PreviewTextInput="RoundnessBox_PreviewTextInput"
                     KeyDown="RoundnessBox_KeyDown"
                     LostKeyboardFocus="RoundnessBox_LostKeyboardFocus" />
            <Slider x:Name="RoundnessSlider"
                    Minimum="0"
                    Maximum="40"
                    IsSnapToTickEnabled="True"
                    TickFrequency="1"
                    VerticalAlignment="Center"
                    AutomationProperties.Name="Pane roundness"
                    ValueChanged="RoundnessSlider_ValueChanged" />
        </DockPanel>
    </StackPanel>
</Border>
```

(`Minimum`/`Maximum` are written out as `0`/`40` here to match the spec's exact values; they must stay equal to `PaneRoundness.Min`/`Max`.)

- [ ] **Step 2: Load the saved value in `LoadGeneral`**

Add to `LoadGeneral()` in `ManagerWindow.xaml.cs`, guarded so it doesn't re-trigger a save:

```csharp
_loading = true;
try
{
    RoundnessSlider.Value = _app.Settings.PaneCornerRadius;
    RoundnessBox.Text = FormatRoundness(_app.Settings.PaneCornerRadius);
}
finally
{
    _loading = false;
}
```

- [ ] **Step 3: Add the event handlers and shared helpers**

```csharp
private void RoundnessSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
{
    if (_loading)
    {
        return;
    }

    SetRoundness(e.NewValue);
}

private void RoundnessBox_PreviewTextInput(object sender, TextCompositionEventArgs e) =>
    e.Handled = !e.Text.All(char.IsAsciiDigit);

private void RoundnessBox_KeyDown(object sender, KeyEventArgs e)
{
    if (e.Key == Key.Enter)
    {
        CommitRoundness();
        e.Handled = true;
    }
    else if (e.Key == Key.Escape)
    {
        RoundnessBox.Text = FormatRoundness(_app.Settings.PaneCornerRadius);
        RoundnessBox.SelectAll();
        e.Handled = true;
    }
}

private void RoundnessBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e) => CommitRoundness();

private void CommitRoundness()
{
    if (_loading)
    {
        return;
    }

    if (PaneRoundness.TryParse(RoundnessBox.Text, out var value))
    {
        SetRoundness(value);
    }
    else
    {
        RoundnessBox.Text = FormatRoundness(_app.Settings.PaneCornerRadius);
    }
}

private void SetRoundness(double value)
{
    var clamped = PaneRoundness.Clamp(value);

    _loading = true;
    try
    {
        RoundnessSlider.Value = clamped;
        RoundnessBox.Text = FormatRoundness(clamped);
    }
    finally
    {
        _loading = false;
    }

    _app.SetPaneCornerRadius(clamped);
}

private static string FormatRoundness(double value) => value.ToString("0", CultureInfo.InvariantCulture);
```

Add `using System.Globalization;` if not already present in `ManagerWindow.xaml.cs`.

- [ ] **Step 4: Build and run the filtered unit tests to confirm nothing broke**

Run: `dotnet build && dotnet test --filter "Category!=Smoke&Category!=E2E"`
Expected: build succeeds, all tests still PASS

- [ ] **Step 5: Commit**

```bash
git add src/GlassLedge.App/ManagerWindow.xaml src/GlassLedge.App/ManagerWindow.xaml.cs
git commit -m "feat: add a pane roundness slider and box to the Manager's General page"
```

---

## Task 7: Version bump

**Files:**
- Modify: `Directory.Build.props:10`

**Interfaces:** none.

- [ ] **Step 1: Bump the version**

Change `<Version>0.9.52</Version>` to `<Version>0.9.5</Version>`.

- [ ] **Step 2: Commit**

```bash
git add Directory.Build.props
git commit -m "chore: bump version to 0.9.5"
```
