# Plugin install & discovery — Implementation Plan

> **For agentic workers:** REQUIRED SUB-SKILL: Use superpowers:subagent-driven-development (recommended) or superpowers:executing-plans to implement this plan task-by-task. Steps use checkbox (`- [ ]`) syntax for tracking.

**Goal:** Let a person install a plugin into GlassLedge, while it's running, by picking a `.zip` file — and let a plugin developer drop a raw folder into the plugins directory and pick it up with a Rescan button — without ever needing a central plugin registry or (for a fresh install) an app restart.

**Architecture:** A new `PluginZipInstaller` in `GlassLedge.Core` extracts a zip into a staging area under the user plugins folder, validated the same way `PluginDiscovery` already validates a dropped-in folder. A fresh install (no existing plugin with that id) is promoted into place immediately and discovery reruns. Updating an already-installed plugin is staged the same way, but applied only after GlassLedge restarts — because the current plugin runtime (`PluginLoader`'s non-collectible `AssemblyLoadContext`) never releases a loaded plugin's files for the life of the process, so there's no way to overwrite them without the process exiting first. A small `RestartCoordinator` lets GlassLedge relaunch itself and have the new process wait for the old one to fully exit before touching anything.

**Tech Stack:** .NET 10, WPF (`GlassLedge.App`), `GlassLedge.Core` (no WPF dependency), `System.IO.Compression`, xUnit.

**Spec:** `docs/superpowers/specs/2026-12-11-plugin-install-design.md`

## Global Constraints

- Every installed/updated/dropped-in plugin lives only under `%APPDATA%\GlassLedge\plugins\<id>` (`SettingsPaths.GetUserPluginsFolder()`) — never beside `GlassLedge.exe`.
- Installing, updating or removing a plugin never writes to any file outside that plugin's own folder. There is no central plugin registry; `plugin.json` is the only place a plugin's data lives.
- `PluginDiscovery`/manifest reading must never execute plugin code — all validation here is file and JSON inspection only, reusing `PluginManifestReader.Parse`.
- A fresh install (no plugin with that id on disk yet) must become available with no restart. Updating an already-installed plugin is the one case allowed to restart GlassLedge, and must tell the person before it does.
- The warning "Only install plugins from sources you trust — plugins run as part of GlassLedge with no sandbox" shows every time a zip is picked, unless suppressed by its own "Don't show this again" setting.
- Overwrite confirmation only asks "replace it?" — it does not also check the beside-exe built-in roster (Clock, Search box) for a colliding id. That gap is accepted, not addressed by this plan.

## Review Focus

- A selected file that isn't a valid zip archive at all (wrong extension renamed, or corrupted) must fail with a plain error, not an unhandled exception. (Task 1)
- A zip entry whose name is crafted to escape the staging folder (`../`, a rooted path) must be rejected before anything is written outside that folder. (Task 1)
- A plugin.json whose `apiVersion` is newer than this GlassLedge supports must be refused by the installer the same way discovery already refuses it, not silently accepted. (Task 1)
- Applying a pending update at startup when the previous plugin's files are still locked (the restart's wait didn't fully release them in time) must not crash startup or lose the pending update — it must be retried on the next launch instead. (Task 2)
- Installing two different plugins as updates before either restart happens must leave both staged and promote both on the next startup, not just the most recent one. (Task 2)

---

### Task 1: Zip extraction into staging

**Files:**
- Create: `src/GlassLedge.Core/Services/PluginZipInstaller.cs`
- Test: `tests/GlassLedge.Tests/PluginZipInstallerTests.cs`

**Interfaces:**
- Consumes: `PluginManifestReader.Parse(string json) -> PluginManifestResult` (existing), `PluginManifestReader.FileName` (= `"plugin.json"`, existing).
- Produces:
  - `public sealed record PluginInstallResult(PluginManifest? Manifest, string? StagingFolder, IReadOnlyList<string> Errors)` with `public bool IsValid => Manifest is not null;`
  - `public static class PluginZipInstaller` with `public const string StagingFolderName = ".staging";` and `public static PluginInstallResult ExtractToStaging(string zipPath, string pluginsRoot)`.
  - Staging layout later tasks rely on: on success, `StagingFolder` is exactly `Path.Combine(pluginsRoot, StagingFolderName, manifest.Id)`, and it contains the plugin's files with any zip-internal folder prefix stripped (so `plugin.json` and the manifest's `Entry` file sit directly inside it).

Behavior `ExtractToStaging` must implement, in order:
1. Open `zipPath` with `ZipFile.OpenRead`. If it isn't a valid zip (`InvalidDataException` or any `IOException`), return `new PluginInstallResult(null, null, ["\"<zipPath file name>\" isn't a valid plugin package (couldn't be opened as a zip)."])` — never let the exception escape.
2. Find `plugin.json` either at the archive root, or inside exactly one top-level folder (an entry named `"<folder>/plugin.json"`, case-insensitive, with no other top-level folder also containing one). If it's at neither, or ambiguous (more than one top-level folder has one), return an error whose text contains `"plugin.json"` and `"root"`. The matching folder name (or none, for root) is the **prefix** stripped from every entry before it's written.
3. Extract every non-directory entry whose name starts with the prefix into a brand-new temp folder, e.g. `Path.Combine(pluginsRoot, StagingFolderName, Guid.NewGuid().ToString("N"))`, stripping the prefix from each entry's relative path. Before writing each entry, reject the whole operation (delete the temp folder, return an error containing `"safe path"`) if the entry's relative path, resolved against the temp folder, doesn't stay inside it — this is the zip-slip guard:
   ```csharp
   var destination = Path.GetFullPath(Path.Combine(tempFolder, relativePath));
   if (!destination.StartsWith(tempFolder + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
   {
       // reject: delete tempFolder, return the error
   }
   ```
4. Read `plugin.json` from the temp folder's root and call `PluginManifestReader.Parse`. If invalid, delete the temp folder and return `new PluginInstallResult(null, null, result.Errors)` verbatim (this is how an `apiVersion` that's too new, or any other manifest problem, gets refused).
5. If valid, confirm `File.Exists(Path.Combine(tempFolder, manifest.Entry))`. If missing, delete the temp folder and return an error containing the entry file's name and `"wasn't found"`.
6. On success: compute `finalFolder = Path.Combine(pluginsRoot, StagingFolderName, manifest.Id)`; if it already exists (a stale leftover), delete it first; move the temp folder to `finalFolder`; return `new PluginInstallResult(manifest, finalFolder, [])`.

- [ ] **Step 1: Write the failing tests**

```csharp
using System.IO.Compression;
using GlassLedge.Core.Services;
using GlassLedge.TestSupport;

namespace GlassLedge.Tests;

public sealed class PluginZipInstallerTests
{
    private static string ValidManifest(string id, string entry = "P.dll") =>
        $$"""{ "id": "{{id}}", "name": "{{id}}", "version": "1", "apiVersion": 1, "entry": "{{entry}}", "entryType": "P.P" }""";

    private static string CreateZip(TempDirectory temp, string name, params (string EntryName, string Content)[] entries)
    {
        var path = temp.Combine(name);
        using var archive = ZipFile.Open(path, ZipArchiveMode.Create);
        foreach (var (entryName, content) in entries)
        {
            using var writer = new StreamWriter(archive.CreateEntry(entryName).Open());
            writer.Write(content);
        }

        return path;
    }

    [Fact]
    public void ExtractToStaging_AcceptsPluginJsonAtRoot()
    {
        using var temp = new TempDirectory();
        var zip = CreateZip(temp, "p.zip", ("plugin.json", ValidManifest("alpha")), ("P.dll", ""));

        var result = PluginZipInstaller.ExtractToStaging(zip, temp.Combine("plugins"));

        Assert.True(result.IsValid);
        Assert.Equal("alpha", result.Manifest!.Id);
        Assert.True(File.Exists(Path.Combine(result.StagingFolder!, "P.dll")));
    }

    [Fact]
    public void ExtractToStaging_AcceptsPluginJsonInsideOneTopLevelFolder()
    {
        using var temp = new TempDirectory();
        var zip = CreateZip(temp, "p.zip", ("alpha/plugin.json", ValidManifest("alpha")), ("alpha/P.dll", ""));

        var result = PluginZipInstaller.ExtractToStaging(zip, temp.Combine("plugins"));

        Assert.True(result.IsValid);
        Assert.True(File.Exists(Path.Combine(result.StagingFolder!, "P.dll")));
    }

    [Fact]
    public void ExtractToStaging_FailsWhenPluginJsonIsMissing()
    {
        using var temp = new TempDirectory();
        var zip = CreateZip(temp, "p.zip", ("P.dll", ""));

        var result = PluginZipInstaller.ExtractToStaging(zip, temp.Combine("plugins"));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("plugin.json") && e.Contains("root"));
    }

    [Fact]
    public void ExtractToStaging_FailsWhenTwoTopLevelFoldersBothHavePluginJson()
    {
        using var temp = new TempDirectory();
        var zip = CreateZip(temp, "p.zip",
            ("a/plugin.json", ValidManifest("a")), ("a/P.dll", ""),
            ("b/plugin.json", ValidManifest("b")), ("b/P.dll", ""));

        var result = PluginZipInstaller.ExtractToStaging(zip, temp.Combine("plugins"));

        Assert.False(result.IsValid);
    }

    [Fact]
    public void ExtractToStaging_FailsOnInvalidManifestJsonAndLeavesNoFiles()
    {
        using var temp = new TempDirectory();
        var pluginsRoot = temp.Combine("plugins");
        var zip = CreateZip(temp, "p.zip", ("plugin.json", "{ not json"), ("P.dll", ""));

        var result = PluginZipInstaller.ExtractToStaging(zip, pluginsRoot);

        Assert.False(result.IsValid);
        var staging = Path.Combine(pluginsRoot, PluginZipInstaller.StagingFolderName);
        Assert.True(!Directory.Exists(staging) || Directory.GetFileSystemEntries(staging).Length == 0);
    }

    [Fact]
    public void ExtractToStaging_RefusesAnApiVersionNewerThanThisGlassLedgeSupports()
    {
        using var temp = new TempDirectory();
        var manifest = """{ "id": "alpha", "name": "alpha", "version": "1", "apiVersion": 99, "entry": "P.dll", "entryType": "P.P" }""";
        var zip = CreateZip(temp, "p.zip", ("plugin.json", manifest), ("P.dll", ""));

        var result = PluginZipInstaller.ExtractToStaging(zip, temp.Combine("plugins"));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("apiVersion"));
    }

    [Fact]
    public void ExtractToStaging_FailsWhenDeclaredEntryFileIsMissing()
    {
        using var temp = new TempDirectory();
        var zip = CreateZip(temp, "p.zip", ("plugin.json", ValidManifest("alpha")));

        var result = PluginZipInstaller.ExtractToStaging(zip, temp.Combine("plugins"));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, e => e.Contains("P.dll") && e.Contains("wasn't found"));
    }

    [Fact]
    public void ExtractToStaging_RejectsPathTraversalEntries()
    {
        using var temp = new TempDirectory();
        var zip = CreateZip(temp, "p.zip",
            ("plugin.json", ValidManifest("alpha")), ("P.dll", ""),
            ("../evil.txt", "escaped"));

        var result = PluginZipInstaller.ExtractToStaging(zip, temp.Combine("plugins"));

        Assert.False(result.IsValid);
        Assert.False(File.Exists(temp.Combine("evil.txt")));
    }

    [Fact]
    public void ExtractToStaging_FailsGracefullyOnANonZipFile()
    {
        using var temp = new TempDirectory();
        var notAZip = temp.Combine("p.zip");
        File.WriteAllText(notAZip, "this is not a zip file");

        var result = PluginZipInstaller.ExtractToStaging(notAZip, temp.Combine("plugins"));

        Assert.False(result.IsValid);
    }
}
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test tests\GlassLedge.Tests --filter "FullyQualifiedName~PluginZipInstallerTests"`
Expected: FAIL (compile error — `PluginZipInstaller` doesn't exist yet)

- [ ] **Step 3: Implement `PluginZipInstaller.ExtractToStaging` in `src/GlassLedge.Core/Services/PluginZipInstaller.cs`**

Follow the six-step behavior above. Reuse `PluginManifestReader.FileName` instead of hard-coding `"plugin.json"`.

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test tests\GlassLedge.Tests --filter "FullyQualifiedName~PluginZipInstallerTests"`
Expected: PASS (all 9 tests)

- [ ] **Step 5: Commit**

```bash
git add src/GlassLedge.Core/Services/PluginZipInstaller.cs tests/GlassLedge.Tests/PluginZipInstallerTests.cs
git commit -m "feat: extract plugin zip packages into a validated staging folder"
```

---

### Task 2: Staging lifecycle — promote, apply pending, cancel

**Files:**
- Modify: `src/GlassLedge.Core/Services/PluginZipInstaller.cs`
- Modify: `tests/GlassLedge.Tests/PluginZipInstallerTests.cs`

**Interfaces:**
- Consumes: `PluginZipInstaller.StagingFolderName` (Task 1); staging layout `<pluginsRoot>\.staging\<id>\` (Task 1).
- Produces:
  - `public static void Promote(string pluginsRoot, string id)` — moves `<pluginsRoot>\.staging\<id>` to `<pluginsRoot>\<id>`, deleting any existing destination first. Throws `DirectoryNotFoundException` if nothing is staged for `id`.
  - `public static void ApplyPending(string pluginsRoot)` — no-op if `<pluginsRoot>\.staging` doesn't exist. Otherwise calls `Promote` for every subfolder name found there; if a single one throws `IOException` or `UnauthorizedAccessException` (its files are still locked), that one is left staged and skipped — the rest still get promoted, and nothing throws out of `ApplyPending`.
  - `public static void CancelStaged(string pluginsRoot, string id)` — deletes `<pluginsRoot>\.staging\<id>` if present; no-op if not.

- [ ] **Step 1: Write the failing tests**

Add to `tests/GlassLedge.Tests/PluginZipInstallerTests.cs`:

```csharp
    [Fact]
    public void Promote_MovesStagedFolderIntoProduction()
    {
        using var temp = new TempDirectory();
        var pluginsRoot = temp.Combine("plugins");
        Directory.CreateDirectory(Path.Combine(pluginsRoot, PluginZipInstaller.StagingFolderName, "alpha"));
        File.WriteAllText(Path.Combine(pluginsRoot, PluginZipInstaller.StagingFolderName, "alpha", "P.dll"), "");

        PluginZipInstaller.Promote(pluginsRoot, "alpha");

        Assert.True(File.Exists(Path.Combine(pluginsRoot, "alpha", "P.dll")));
        Assert.False(Directory.Exists(Path.Combine(pluginsRoot, PluginZipInstaller.StagingFolderName, "alpha")));
    }

    [Fact]
    public void Promote_ReplacesAnExistingProductionFolder()
    {
        using var temp = new TempDirectory();
        var pluginsRoot = temp.Combine("plugins");
        Directory.CreateDirectory(Path.Combine(pluginsRoot, "alpha"));
        File.WriteAllText(Path.Combine(pluginsRoot, "alpha", "old.txt"), "");
        Directory.CreateDirectory(Path.Combine(pluginsRoot, PluginZipInstaller.StagingFolderName, "alpha"));
        File.WriteAllText(Path.Combine(pluginsRoot, PluginZipInstaller.StagingFolderName, "alpha", "new.txt"), "");

        PluginZipInstaller.Promote(pluginsRoot, "alpha");

        Assert.False(File.Exists(Path.Combine(pluginsRoot, "alpha", "old.txt")));
        Assert.True(File.Exists(Path.Combine(pluginsRoot, "alpha", "new.txt")));
    }

    [Fact]
    public void Promote_ThrowsWhenNothingIsStaged()
    {
        using var temp = new TempDirectory();

        Assert.Throws<DirectoryNotFoundException>(() => PluginZipInstaller.Promote(temp.Combine("plugins"), "ghost"));
    }

    [Fact]
    public void ApplyPending_DoesNothingWhenThereIsNoStagingFolder()
    {
        using var temp = new TempDirectory();

        PluginZipInstaller.ApplyPending(temp.Combine("plugins")); // must not throw
    }

    [Fact]
    public void ApplyPending_PromotesEveryStagedPlugin()
    {
        using var temp = new TempDirectory();
        var pluginsRoot = temp.Combine("plugins");
        foreach (var id in new[] { "alpha", "beta" })
        {
            Directory.CreateDirectory(Path.Combine(pluginsRoot, PluginZipInstaller.StagingFolderName, id));
            File.WriteAllText(Path.Combine(pluginsRoot, PluginZipInstaller.StagingFolderName, id, "P.dll"), "");
        }

        PluginZipInstaller.ApplyPending(pluginsRoot);

        Assert.True(File.Exists(Path.Combine(pluginsRoot, "alpha", "P.dll")));
        Assert.True(File.Exists(Path.Combine(pluginsRoot, "beta", "P.dll")));
    }

    [Fact]
    public void ApplyPending_LeavesAPluginStagedIfItsFilesAreStillLocked()
    {
        using var temp = new TempDirectory();
        var pluginsRoot = temp.Combine("plugins");
        var production = Path.Combine(pluginsRoot, "alpha");
        Directory.CreateDirectory(production);
        var lockedFile = Path.Combine(production, "P.dll");
        File.WriteAllText(lockedFile, "");
        Directory.CreateDirectory(Path.Combine(pluginsRoot, PluginZipInstaller.StagingFolderName, "alpha"));
        File.WriteAllText(Path.Combine(pluginsRoot, PluginZipInstaller.StagingFolderName, "alpha", "P.dll"), "");

        using (var stream = new FileStream(lockedFile, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            PluginZipInstaller.ApplyPending(pluginsRoot); // must not throw
        }

        Assert.True(Directory.Exists(Path.Combine(pluginsRoot, PluginZipInstaller.StagingFolderName, "alpha")));
    }

    [Fact]
    public void CancelStaged_RemovesOnlyTheNamedStagingFolder()
    {
        using var temp = new TempDirectory();
        var pluginsRoot = temp.Combine("plugins");
        foreach (var id in new[] { "alpha", "beta" })
        {
            Directory.CreateDirectory(Path.Combine(pluginsRoot, PluginZipInstaller.StagingFolderName, id));
        }

        PluginZipInstaller.CancelStaged(pluginsRoot, "alpha");

        Assert.False(Directory.Exists(Path.Combine(pluginsRoot, PluginZipInstaller.StagingFolderName, "alpha")));
        Assert.True(Directory.Exists(Path.Combine(pluginsRoot, PluginZipInstaller.StagingFolderName, "beta")));
        Assert.False(Directory.Exists(Path.Combine(pluginsRoot, "alpha")));
    }
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test tests\GlassLedge.Tests --filter "FullyQualifiedName~PluginZipInstallerTests"`
Expected: FAIL (compile error — `Promote`/`ApplyPending`/`CancelStaged` don't exist yet)

- [ ] **Step 3: Implement `Promote`, `ApplyPending`, `CancelStaged` in `src/GlassLedge.Core/Services/PluginZipInstaller.cs`**

- [ ] **Step 4: Run tests to verify they pass**

Run: `dotnet test tests\GlassLedge.Tests --filter "FullyQualifiedName~PluginZipInstallerTests"`
Expected: PASS (all 16 tests in the file)

- [ ] **Step 5: Commit**

```bash
git add src/GlassLedge.Core/Services/PluginZipInstaller.cs tests/GlassLedge.Tests/PluginZipInstallerTests.cs
git commit -m "feat: promote staged plugins into place, resiliently"
```

---

### Task 3: Startup & restart wiring

**Files:**
- Create: `src/GlassLedge.Core/Services/RestartCoordinator.cs`
- Test: `tests/GlassLedge.Tests/RestartCoordinatorTests.cs`
- Modify: `src/GlassLedge.Core/Models/AppSettings.cs`
- Modify: `tests/GlassLedge.Tests/PluginSettingsTests.cs`
- Modify: `src/GlassLedge.App/PluginManager.cs`
- Modify: `src/GlassLedge.App/App.xaml.cs`

**Interfaces:**
- Consumes: `PluginZipInstaller.ApplyPending(string pluginsRoot)` (Task 2), `SettingsPaths.GetUserPluginsFolder()` (existing), `PluginDiscovery.Find` / `PluginManager.SearchFolders` (existing).
- Produces:
  - `public static class RestartCoordinator` with `public static string[] BuildRestartArgs(int waitForProcessId)` and `public static bool TryParseWaitPid(string[] args, out int pid)`.
  - `AppSettings.WarnBeforePluginInstall` (`bool`, default `true`) — consumed by Task 5.
  - `PluginManager.Rescan()` (`internal void`) — reruns discovery, updating `Available`/`Problems`. Consumed by Task 5.
  - `App.RestartToApplyPluginUpdate()` (`internal void`) — consumed by Task 5.

- [ ] **Step 1: Write the failing tests**

```csharp
using GlassLedge.Core.Services;

namespace GlassLedge.Tests;

public sealed class RestartCoordinatorTests
{
    [Fact]
    public void BuildRestartArgs_ProducesAParsablePidArgument()
    {
        var args = RestartCoordinator.BuildRestartArgs(1234);

        Assert.True(RestartCoordinator.TryParseWaitPid(args, out var pid));
        Assert.Equal(1234, pid);
    }

    [Fact]
    public void TryParseWaitPid_ReturnsFalseForUnrelatedArgs()
    {
        Assert.False(RestartCoordinator.TryParseWaitPid(["--something-else"], out _));
    }

    [Fact]
    public void TryParseWaitPid_ReturnsFalseForEmptyArgs()
    {
        Assert.False(RestartCoordinator.TryParseWaitPid([], out _));
    }

    [Fact]
    public void TryParseWaitPid_ReturnsFalseForANonNumericPid()
    {
        Assert.False(RestartCoordinator.TryParseWaitPid(["--restart-wait=notanumber"], out _));
    }
}
```

Add to `tests/GlassLedge.Tests/PluginSettingsTests.cs`:

```csharp
    [Fact]
    public void AppSettings_WarnBeforePluginInstall_DefaultsToTrueAndRoundTrips()
    {
        Assert.True(new AppSettings().WarnBeforePluginInstall);

        using var temp = new TempDirectory();
        var store = new JsonSettingsStore(temp.Combine("settings.json"));
        store.Save(new AppSettings { WarnBeforePluginInstall = false });

        Assert.False(store.Load().WarnBeforePluginInstall);
    }
```

- [ ] **Step 2: Run tests to verify they fail**

Run: `dotnet test tests\GlassLedge.Tests --filter "FullyQualifiedName~RestartCoordinatorTests|FullyQualifiedName~PluginSettingsTests"`
Expected: FAIL (compile errors — `RestartCoordinator` and `AppSettings.WarnBeforePluginInstall` don't exist yet)

- [ ] **Step 3: Implement `RestartCoordinator` in `src/GlassLedge.Core/Services/RestartCoordinator.cs`**

`BuildRestartArgs(pid)` returns a single arg `$"--restart-wait={pid}"`. `TryParseWaitPid` looks for an arg starting with that prefix and `int.TryParse`s the remainder.

- [ ] **Step 4: Add `WarnBeforePluginInstall` to `AppSettings`**

`public bool WarnBeforePluginInstall { get; set; } = true;` next to the other General-page properties.

- [ ] **Step 5: Run tests to verify they pass**

Run: `dotnet test tests\GlassLedge.Tests --filter "FullyQualifiedName~RestartCoordinatorTests|FullyQualifiedName~PluginSettingsTests"`
Expected: PASS

- [ ] **Step 6: Add `PluginManager.Rescan()`**

In `src/GlassLedge.App/PluginManager.cs`, next to `SetEnabled`:

```csharp
/// <summary>Re-reads every plugin folder, so one dropped in or installed while running shows up in Add pane.</summary>
internal void Rescan() => _discovery = PluginDiscovery.Find(SearchFolders);
```

- [ ] **Step 7: Wire startup and restart handling into `App.xaml.cs`**

In `OnStartup`, before the existing single-instance mutex block: if `RestartCoordinator.TryParseWaitPid(e.Args, out var pid)`, wait (best effort, bounded — e.g. up to 10 seconds) for that process to exit before continuing:

```csharp
if (RestartCoordinator.TryParseWaitPid(e.Args, out var pid))
{
    try { Process.GetProcessById(pid).WaitForExit(TimeSpan.FromSeconds(10)); }
    catch (ArgumentException) { /* already gone */ }
}
```

Immediately before the existing `Plugins.Start(_settings.AllowPlugins);` call, add:

```csharp
PluginZipInstaller.ApplyPending(SettingsPaths.GetUserPluginsFolder());
```

Add a new method:

```csharp
/// <summary>Relaunches GlassLedge so a staged plugin update can be applied once this process has exited.</summary>
internal void RestartToApplyPluginUpdate()
{
    var args = RestartCoordinator.BuildRestartArgs(Environment.ProcessId);
    Process.Start(new ProcessStartInfo(Environment.ProcessPath!)
    {
        Arguments = string.Join(" ", args),
        UseShellExecute = true,
    });
    Shutdown();
}
```

- [ ] **Step 8: Build to verify it compiles**

Run: `dotnet build`
Expected: Build succeeds

- [ ] **Step 9: Commit**

```bash
git add src/GlassLedge.Core/Services/RestartCoordinator.cs tests/GlassLedge.Tests/RestartCoordinatorTests.cs src/GlassLedge.Core/Models/AppSettings.cs tests/GlassLedge.Tests/PluginSettingsTests.cs src/GlassLedge.App/PluginManager.cs src/GlassLedge.App/App.xaml.cs
git commit -m "feat: apply staged plugin updates at startup and support self-restart"
```

---

### Task 4: Install-warning dialog

**Files:**
- Create: `src/GlassLedge.App/PluginInstallWarningWindow.xaml`
- Create: `src/GlassLedge.App/PluginInstallWarningWindow.xaml.cs`

**Interfaces:**
- Produces: `internal partial class PluginInstallWarningWindow : Window` with a parameterless constructor, shown via `ShowDialog() == true` meaning "proceed," and `internal bool SuppressFutureWarnings { get; }` readable after the dialog closes. Consumed by Task 5.

- [ ] **Step 1: Create `PluginInstallWarningWindow.xaml`**

A plain dialog window (follow `ColorPickerWindow.xaml`'s window chrome and `BrandStyles.xaml` resources for visual consistency). Contents:
- Title/heading: "Install plugin"
- Body text: "Only install plugins from sources you trust. Plugins run as part of GlassLedge with no sandbox."
- `CheckBox x:Name="DontShowAgainCheckBox"` labeled "Don't show this again"
- `Button Content="Install" IsDefault="True" Click="Install_Click"` and `Button Content="Cancel" IsCancel="True"`

- [ ] **Step 2: Implement `PluginInstallWarningWindow.xaml.cs`**

```csharp
internal partial class PluginInstallWarningWindow : Window
{
    internal bool SuppressFutureWarnings { get; private set; }

    internal PluginInstallWarningWindow() => InitializeComponent();

    private void Install_Click(object sender, RoutedEventArgs e)
    {
        SuppressFutureWarnings = DontShowAgainCheckBox.IsChecked == true;
        DialogResult = true;
    }
}
```

- [ ] **Step 3: Build to verify it compiles**

Run: `dotnet build`
Expected: Build succeeds

- [ ] **Step 4: Commit**

```bash
git add src/GlassLedge.App/PluginInstallWarningWindow.xaml src/GlassLedge.App/PluginInstallWarningWindow.xaml.cs
git commit -m "feat: add the plugin-install trust warning dialog"
```

---

### Task 5: "Install plugin…" and "Rescan" buttons

**Files:**
- Modify: `src/GlassLedge.App/ManagerWindow.xaml`
- Modify: `src/GlassLedge.App/ManagerWindow.xaml.cs`

**Interfaces:**
- Consumes: `PluginZipInstaller.ExtractToStaging`, `.Promote`, `.CancelStaged` (Tasks 1–2); `SettingsPaths.GetUserPluginsFolder()` (existing); `AppSettings.WarnBeforePluginInstall` (Task 3); `PluginManager.Rescan()`, `App.RestartToApplyPluginUpdate()` (Task 3); `PluginInstallWarningWindow` (Task 4); existing `_app.Plugins.Available`, `_app.SaveSettings()`, `RefreshWidgets(select: null)`.

- [ ] **Step 1: Add the buttons to `ManagerWindow.xaml`**

In the General page, in a new card below the existing "Plugin warning" banner (after the `</Border>` that closes it, before the "Pane roundness" card): a card titled "Plugins" containing two buttons, `Style="{StaticResource BrandSecondaryButtonStyle}"`:
- `x:Name="InstallPluginButton" Content="_Install plugin…" Click="InstallPluginButton_Click"`
- `x:Name="RescanPluginsButton" Content="_Rescan" Click="RescanPluginsButton_Click"`

- [ ] **Step 2: Implement the handlers in `ManagerWindow.xaml.cs`**

```csharp
private void RescanPluginsButton_Click(object sender, RoutedEventArgs e)
{
    _app.Plugins.Rescan();
    RefreshWidgets(select: null);
}

private void InstallPluginButton_Click(object sender, RoutedEventArgs e)
{
    var dialog = new OpenFileDialog { Title = "Install plugin", Filter = "Plugin package (*.zip)|*.zip" };
    if (dialog.ShowDialog(this) != true)
    {
        return;
    }

    if (_app.Settings.WarnBeforePluginInstall)
    {
        var warning = new PluginInstallWarningWindow { Owner = this };
        if (warning.ShowDialog() != true)
        {
            return;
        }

        if (warning.SuppressFutureWarnings)
        {
            _app.Settings.WarnBeforePluginInstall = false;
            _app.SaveSettings();
        }
    }

    var pluginsRoot = SettingsPaths.GetUserPluginsFolder();
    var result = PluginZipInstaller.ExtractToStaging(dialog.FileName, pluginsRoot);
    if (!result.IsValid)
    {
        MessageBox.Show(this, string.Join("\n", result.Errors), "Couldn't install plugin",
            MessageBoxButton.OK, MessageBoxImage.Error);
        return;
    }

    var manifest = result.Manifest!;
    var productionFolder = Path.Combine(pluginsRoot, manifest.Id);
    if (!Directory.Exists(productionFolder))
    {
        PluginZipInstaller.Promote(pluginsRoot, manifest.Id);
        _app.Plugins.Rescan();
        RefreshWidgets(select: null);
        MessageBox.Show(this, $"\"{manifest.Name}\" is installed and ready to add.", "Plugin installed",
            MessageBoxButton.OK, MessageBoxImage.Information);
        return;
    }

    var existing = _app.Plugins.Available.FirstOrDefault(p =>
        string.Equals(p.Manifest.Id, manifest.Id, StringComparison.OrdinalIgnoreCase));
    var existingVersion = existing?.Manifest.Version ?? "unknown";
    var answer = MessageBox.Show(
        this,
        $"\"{manifest.Name}\" is already installed (version {existingVersion}). Replace it with version {manifest.Version}?",
        "Replace plugin",
        MessageBoxButton.YesNo,
        MessageBoxImage.Question);

    if (answer != MessageBoxResult.Yes)
    {
        PluginZipInstaller.CancelStaged(pluginsRoot, manifest.Id);
        return;
    }

    MessageBox.Show(this, "GlassLedge needs to restart to finish installing this update.", "Restart required",
        MessageBoxButton.OK, MessageBoxImage.Information);
    _app.RestartToApplyPluginUpdate();
}
```

- [ ] **Step 3: Build to verify it compiles**

Run: `dotnet build`
Expected: Build succeeds

- [ ] **Step 4: Manual verification**

Run the app (`dotnet run --project src\GlassLedge.App`), turn on Allow plugins, and:
1. Zip up the `clock` plugin folder under a different id (e.g. copy to `test-clock`, edit its `plugin.json` id/folder name to match) and install it via **Install plugin…** — confirm it appears in **Add pane** immediately, no restart.
2. Install the same zip again — confirm the "replace it?" prompt appears, and choosing No leaves the original untouched.
3. Choosing Yes shows the restart notice, GlassLedge relaunches, and the plugin is still there afterward.
4. Copy a plugin folder by hand into `%APPDATA%\GlassLedge\plugins`, click **Rescan**, and confirm it appears in **Add pane** with no restart.

- [ ] **Step 5: Commit**

```bash
git add src/GlassLedge.App/ManagerWindow.xaml src/GlassLedge.App/ManagerWindow.xaml.cs
git commit -m "feat: install plugins from a zip, and rescan for ones dropped in by hand"
```
