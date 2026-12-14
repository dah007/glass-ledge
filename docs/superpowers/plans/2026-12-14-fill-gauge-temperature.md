# Fill gauge: Temperature option Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Add a third Show option, Temperature, to the Fill gauge plugin pane, reading the
system's ACPI thermal zone via WMI, with a graceful "n/a" degrade where unavailable.

**Architecture:** One new static read in `SystemReadings` (WMI via the `System.Management`
package), one new `FillMetric` enum value, and one new branch in `FillGaugeView.Refresh` that maps
a Celsius reading (or its absence) onto the existing percent/value/label/hot shape every other
metric already uses. No change to persistence, the menu-building code, or the drawing code.

**Tech Stack:** C#, WPF, net10.0-windows, `System.Management` (new dependency), xUnit.

**Spec:** [docs/superpowers/specs/2026-12-14-fill-gauge-temperature-design.md](../specs/2026-12-14-fill-gauge-temperature-design.md)

## Global Constraints

- No admin rights, no vendor/kernel driver. `System.Management` is the one accepted new package.
- Celsius only; no unit setting.
- `FillColors.HotAt` (75) stays the one hot-cutoff constant, now read as 75°C for this metric too.
- `FillStore`'s on-disk format is untouched — the new enum value must round-trip through the
  existing `Enum.ToString()` / `Enum.TryParse` / `Enum.IsDefined` logic with no format change.
- A missing/stale/implausible WMI reading must show `"n/a"`, never a wrong number and never a crash.

## Review Focus

- **WMI unsupported or throws on this machine (common on many consumer PCs):** `Temperature()`
  must return `null`, not throw out of `Refresh`'s call path — covered in Task 1's tests and
  Task 2's "null path" test.
- **WMI returns a frozen/garbage value (e.g. 0 K, or a fixed value that never changes):** values
  outside a sane range must be discarded as `null` rather than displayed as a real reading —
  covered in Task 1 by the range check and its test.
- **Existing saved panes with `Metric: "Cpu"` or `"Memory"` on disk:** must keep loading exactly as
  today once a third enum value exists — covered by Task 2's existing-behavior check (no change
  needed to `FillStoreTests`-equivalent coverage already in `FillGaugeViewTests`, but the task
  re-runs it to confirm).
- **Switching to Temperature then back to CPU/Memory on the same pane, repeatedly:** `_painted`
  memoization in `FillGaugeView.ApplyColors()` keys off `(Colors, hot, highContrast)` — a reading
  of `null` must still produce a stable, non-flickering "n/a" state rather than toggling `hot`
  unpredictably — covered in Task 2's "null path" test asserting `hot` is always `false` for `null`.
- **The Show menu's item ordering/labels users already depend on:** adding Temperature must not
  reorder or rename CPU/Memory's existing menu entries — covered by Task 2's updated menu test
  asserting the full three-item label list, not just the count.

---

## Task 1: `SystemReadings.Temperature()`

**Files:**
- Modify: `plugins/fill-gauge/FillGauge.csproj` (add `System.Management` package reference)
- Modify: `plugins/fill-gauge/SystemReadings.cs` (add `Temperature()`)
- Test: `tests/GlassLedge.Plugins.Tests/FillGaugeViewTests.cs` (add the new test; this file already
  holds `SystemReadings` tests like `Memory_IsAPercentage`, so the new one joins it rather than
  starting a separate file)

**Interfaces:**
- Produces: `internal static double? SystemReadings.Temperature()` — Celsius, or `null` if
  unavailable/implausible. Consumed by Task 2.

- [ ] **Step 1: Write the failing test**

```csharp
[Fact]
public void Temperature_IsPlausibleOrUnavailable()
{
    var temperature = SystemReadings.Temperature();

    Assert.True(temperature is null || temperature is >= -40 and <= 150);
}
```

- [ ] **Step 2: Run test to verify it fails**

Run: `dotnet test tests/GlassLedge.Plugins.Tests --filter "Temperature_IsPlausibleOrUnavailable"`
Expected: FAIL (build error — `SystemReadings.Temperature` does not exist yet)

- [ ] **Step 3: Add the `System.Management` package reference**

In `plugins/fill-gauge/FillGauge.csproj`, inside the existing `ItemGroup` that holds the
`ProjectReference` (or a new one next to it — follow whichever reads more consistently with the
file's existing grouping), add:

```xml
<PackageReference Include="System.Management" Version="9.0.0" />
```

Use whatever version restores cleanly against `net10.0-windows` if `9.0.0` does not (check
`dotnet restore` output); this is the spec's one explicitly-deferred choice.

- [ ] **Step 4: Implement `Temperature()` in `plugins/fill-gauge/SystemReadings.cs`**

```csharp
/// <summary>The first ACPI thermal zone's temperature in Celsius, or null if the system doesn't
/// expose one, the WMI query fails, or the zone reports an implausible value (outside -40..150°C,
/// which a frozen or unsupported sensor sometimes does).</summary>
internal static double? Temperature()
```

Query `root\WMI`, class `MSAcpi_ThermalZoneTemperature`, property `CurrentTemperature`, via
`System.Management.ManagementObjectSearcher`, over the first result only. `CurrentTemperature` is
tenths of a Kelvin: `celsius = (raw / 10.0) - 273.15`. Catch `ManagementException` (and any
exception the searcher's enumeration can throw on an unsupported system) and return `null`. Return
`null` also when the result set is empty, or when the computed Celsius value falls outside
`-40..150`.

- [ ] **Step 5: Run test to verify it passes**

Run: `dotnet test tests/GlassLedge.Plugins.Tests --filter "Temperature_IsPlausibleOrUnavailable"`
Expected: PASS

- [ ] **Step 6: Commit**

```bash
git add plugins/fill-gauge/FillGauge.csproj plugins/fill-gauge/SystemReadings.cs tests/GlassLedge.Plugins.Tests/FillGaugeViewTests.cs
git commit -m "fill-gauge: read CPU temperature via WMI"
```

## Task 2: `FillMetric.Temperature` end to end (enum, menu, gauge display, README)

**Files:**
- Modify: `plugins/fill-gauge/FillColors.cs` (`FillMetric` enum)
- Modify: `plugins/fill-gauge/FillGaugeView.cs` (`NameOf`, `Refresh`)
- Modify: `plugins/fill-gauge/README.md`
- Test: `tests/GlassLedge.Plugins.Tests/FillGaugeViewTests.cs`

**Interfaces:**
- Consumes: `SystemReadings.Temperature()` from Task 1.
- Produces: `FillMetric.Temperature` (new enum member) and `FillGaugeView.NameOf(FillMetric.Temperature) == "Temperature"`, used nowhere outside this plugin.

- [ ] **Step 1: Write the failing tests**

```csharp
[Fact]
public void TheMenu_OffersShowAndColors()
{
    Sta.Run(() =>
    {
        var view = new FillGaugeView(new FakeWidgetContext());

        var items = view.CreateMenuItems().ToList();

        Assert.Equal(["Show", "Fill colors…"], items.Select(item => (string)item.Header));
        Assert.Equal(["CPU", "Memory", "Temperature"], items[0].Items.Cast<MenuItem>().Select(i => (string)i.Header));
    });
}

[Fact]
public void Temperature_ShowsNaWhenUnavailable()
{
    Sta.Run(() =>
    {
        var view = new FillGaugeView(new FakeWidgetContext());

        view.SetMetric(FillMetric.Temperature);

        if (SystemReadings.Temperature() is null)
        {
            Assert.Equal("n/a", view.Face.ValueText);
            Assert.False(view.IsHot);
        }
    });
}
```

(`TheMenu_OffersShowAndColors` replaces the existing version of itself — update it in place rather
than adding a duplicate test name.)

The second test is conditional on the live machine actually lacking a thermal zone (mirrors Task
1's live-system testing style); if `Temperature()` returns a value on the machine running the
suite, the test is a no-op pass, consistent with the spec's "What's left to the builder" note
about not restructuring `SystemReadings` for DI within this feature's scope. This requires two
small test-only surface additions: `FillFace.ValueText` (read `_value.Text`) and `FillGaugeView.IsHot`
(read whatever private hot flag `ApplyColors()` already computes) — add both as `internal` read-only
properties.

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test tests/GlassLedge.Plugins.Tests --filter "TheMenu_OffersShowAndColors|Temperature_ShowsNaWhenUnavailable"`
Expected: FAIL (compile error — `FillMetric.Temperature`, `FillFace.ValueText`, `FillGaugeView.IsHot` don't exist yet)

- [ ] **Step 3: Add `FillMetric.Temperature`**

In `plugins/fill-gauge/FillColors.cs`, add a third member to the `FillMetric` enum, after
`Memory`, with a doc comment matching the existing two members' style (e.g. "The first ACPI
thermal zone's reading, in Celsius, or unavailable on many PCs.").

- [ ] **Step 4: Update `FillGaugeView.NameOf`**

Change the current ternary to a `switch` expression (three cases now rules out a clean
true/false ternary):

```csharp
internal static string NameOf(FillMetric metric) => metric switch
{
    FillMetric.Cpu => "CPU",
    FillMetric.Memory => "Memory",
    FillMetric.Temperature => "Temperature",
    _ => throw new ArgumentOutOfRangeException(nameof(metric)),
};
```

- [ ] **Step 5: Add the `Temperature` branch to `Refresh`**

Replace the current two-way ternary in `Refresh(bool animate)`:

```csharp
var (percent, value, label) = Metric switch
{
    FillMetric.Cpu => Percent(_readings.Cpu(), "CPU"),
    FillMetric.Memory => Percent(SystemReadings.Memory(), "Memory"),
    FillMetric.Temperature => TemperatureReading(),
    _ => throw new ArgumentOutOfRangeException(),
};
```

Add a private helper alongside the existing `Percent` helper:

```csharp
private static (double Percent, string Value, string Label) TemperatureReading()
{
    var reading = SystemReadings.Temperature();
    return reading is null
        ? (0, "n/a", "Temp")
        : (Math.Clamp(reading.Value, 0, 100), $"{Math.Round(reading.Value):0}°C", "Temp");
}
```

`ApplyColors()`'s existing `hot = _percent >= FillColors.HotAt` already gives the right "never hot
when n/a" behavior for free, since the n/a branch sets `_percent` to `0`.

- [ ] **Step 6: Add the two test-only properties**

In `plugins/fill-gauge/FillFace.cs`: `internal string ValueText => _value.Text;`

In `plugins/fill-gauge/FillGaugeView.cs`: `internal bool IsHot => _painted is { Hot: true };`

- [ ] **Step 7: Update the README**

In `plugins/fill-gauge/README.md`, add a third bullet after Memory:

```markdown
- **Temperature**: the first ACPI thermal zone's reading, best-effort. Many PCs don't expose
  this, or report it unreliably; when that's the case the gauge reads "n/a" instead of a number.
```

Leave the existing "Fan speed isn't offered" paragraph as-is.

- [ ] **Step 8: Run tests to verify they pass**

Run: `dotnet test tests/GlassLedge.Plugins.Tests --filter "FillGaugeViewTests"`
Expected: PASS (all tests in the file, including the two from Task 1/2 and the pre-existing ones)

- [ ] **Step 9: Run the full unit-test suite**

Run: `dotnet test --filter "Category!=Smoke&Category!=E2E"`
Expected: PASS

- [ ] **Step 10: Commit**

```bash
git add plugins/fill-gauge/FillColors.cs plugins/fill-gauge/FillGaugeView.cs plugins/fill-gauge/FillFace.cs plugins/fill-gauge/README.md tests/GlassLedge.Plugins.Tests/FillGaugeViewTests.cs
git commit -m "fill-gauge: add Temperature to the Show menu"
```
