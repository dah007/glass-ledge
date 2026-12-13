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
        Assert.Contains(result.Errors, e => e.Contains("plugin.json") && e.Contains("root"));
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
        Assert.Contains(result.Errors, e => e.Contains("Update GlassLedge"));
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
}
