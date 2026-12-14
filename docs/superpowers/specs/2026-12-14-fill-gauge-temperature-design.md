# Fill gauge: add a Temperature option

## Intent and why

The user wants the Fill gauge pane to offer more than CPU and Memory. Temperature and fan speed
were both considered; fan speed has no standard, driver-free Windows API (confirmed by research
during this conversation — the only route is a third-party library like LibreHardwareMonitorLib,
which needs a kernel-mode driver, admin elevation for the whole app, and is blocked outright on
Windows 11 machines with Memory Integrity/HVCI on). The user chose Temperature only, via the
built-in WMI thermal-zone class, keeping the plugin's existing "no admin rights" posture.

## Goals

- A third **Show** option, **Temperature**, next to CPU and Memory, on the Fill gauge pane.
- No admin rights, no vendor driver. One new dependency: the `System.Management` NuGet package
  (Microsoft-maintained), needed to query WMI from .NET without hand-written COM interop.
- Graceful degrade: many consumer PCs don't expose ACPI thermal-zone data, or it goes stale. The
  pane must never crash or show garbage — it shows `"n/a"` instead.

## Non-goals

- Fan speed. Still not offered; the README's existing explanation stays, with a short update
  noting Temperature's own best-effort caveat alongside it.
- Per-core temperatures, a unit (°C/°F) choice, or any new settings UI. Celsius only, read as the
  ACPI thermal zone reports it (zone-level, not per-core).
- Any change to `FillStore`'s file format. A third enum value round-trips through the existing
  `Enum.ToString()`/`Enum.IsDefined` logic unchanged.

## Anti-goals

- A Temperature option that silently shows a wrong number (unit-conversion bug, stale WMI value
  treated as fresh) rather than admitting it doesn't know.
- A menu that appears and disappears depending on whether a single probe happened to succeed —
  confusing. The Show menu always offers Temperature; availability is a per-reading concern, not a
  menu-building one.

## Constraints

- `SystemReadings` (`plugins/fill-gauge/SystemReadings.cs`) is documented as needing "no extra
  packages and no elevated rights" — adding `System.Management` is a one-line exception to "no
  extra packages" that the user has already accepted; it remains true that no elevation is needed.
- `FillGaugeView.Refresh` (`plugins/fill-gauge/FillGaugeView.cs:133-143`) assumes every metric maps
  cleanly to a 0–100 percent and a short value string; Temperature has to fit that shape rather
  than changing it, since Memory's `Percent(...)` helper is shared.
- `FillColors.HotAt` (75) is reused unchanged as the "too warm" cutoff for Temperature, read now as
  75°C rather than 75% load — close enough to where a CPU is genuinely running hot to carry over
  without a separate constant.

## Approaches considered

1. **LibreHardwareMonitorLib for temp and fan.** Rejected: needs admin elevation for the whole
   app, installs a kernel-mode driver, and is blocked on Memory Integrity/HVCI systems — a
   significant reliability and trust cost for a "nice to have" reading.
2. **WMI `MSAcpi_ThermalZoneTemperature`, best-effort, Temperature only.** Chosen. No admin rights,
   one well-known Microsoft-maintained package, degrades to `"n/a"` where unsupported.

## The decided how

### `SystemReadings.cs`

```csharp
/// <summary>The first ACPI thermal zone's temperature in Celsius, or null if the system doesn't
/// expose one, the WMI query fails, or the zone reports an implausible value.</summary>
internal static double? Temperature()
```

- Queries `root\WMI`, `SELECT CurrentTemperature FROM MSAcpi_ThermalZoneTemperature` via
  `System.Management.ManagementObjectSearcher`, takes the first result.
- `CurrentTemperature` is tenths of a Kelvin: `celsius = (raw / 10.0) - 273.15`.
- Returns `null` on any `ManagementException`, on an empty result set, or when the computed value
  falls outside a sane human-environment range (below -40°C or above 150°C) — a freeze/garbage
  value some firmware reports rather than "unsupported" is still worth discarding as unavailable.
- `FillGauge.csproj` gains `<PackageReference Include="System.Management" Version="..." />` (latest
  stable at implementation time).

### `FillColors.cs`

- `FillMetric` gains `Temperature`.
- A `NameOf`-style mapping (currently a ternary in `FillGaugeView.NameOf`) gains a `Temperature =>
  "Temperature"` arm.

### `FillGaugeView.cs`

- `Refresh(bool animate)`'s three-way switch on `Metric` gains a `Temperature` branch:
  - `_readings.Temperature()` returns `double? reading`.
  - If `reading is null`: percent `0`, value `"n/a"`, label `"Temp"`, never hot.
  - Else: percent `Math.Clamp(reading.Value, 0, 100)` (0°C → 0%, 100°C → 100%, matching
    `FillColors.HotAt = 75` as the existing hot cutoff), value `$"{Math.Round(reading.Value):0}°C"`,
    label `"Temp"`.
- `CreateMenuItems()`'s `Show` submenu is unchanged in structure — it already iterates
  `Enum.GetValues<FillMetric>()`, so the third value appears automatically once `FillMetric` and
  `NameOf` both know about it.

### README (`plugins/fill-gauge/README.md`)

- Add a third bullet: **Temperature**: the first ACPI thermal zone's reading, best-effort — many
  PCs don't expose this, or report it unreliably, in which case the gauge reads "n/a".
- Keep the existing "Fan speed isn't offered" paragraph, as the reason is unchanged.

## Tests

- `SystemReadingsTests` (new, mirroring `Cpu_IsTheShareOfTimeNotIdle`'s style): the Kelvin→Celsius
  conversion is pure arithmetic, but `Temperature()` itself talks to live WMI, so test it by calling
  it and asserting the result is either `null` or within `-40..150` — the same shape as
  `Memory_IsAPercentage`'s live-system assertion.
- `FillGaugeViewTests.TheMenu_OffersShowAndColors`: item count assertion moves from 2 to 3.
- New test: a `FillGaugeView` constructed with `Metric.Temperature` and a reading of `null` (inject
  via a seam — see "What's left to the builder") shows `"n/a"` and 0% fill, not hot.

## What's left to the builder

- Exact seam for forcing `SystemReadings.Temperature()` to return `null` in a test without relying
  on the test machine's own hardware: `SystemReadings` is currently a concrete `internal sealed
  class`/`static` mix (`Cpu()` instance, `Memory()`/now `Temperature()` static) constructed directly
  by `FillGaugeView`; the existing tests exercise it live rather than mocking it, and the simplest
  consistent path is to follow that precedent (assert `Temperature()` returns a plausible value or
  null, rather than forcing a `null` case through DI) unless the builder finds a cheap way to inject
  a fake reading without restructuring the class beyond this feature's scope.
- The exact `System.Management` NuGet version to pin — use whatever restores cleanly against
  `net10.0-windows` at implementation time.
