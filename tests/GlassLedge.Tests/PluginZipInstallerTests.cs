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
}
