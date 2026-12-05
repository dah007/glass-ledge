using System.IO;
using System.Text.Json;
using GlassLedge.Core.Services;

namespace GlassLedge.Tests;

public sealed class DotNetRuntimesTests
{
    private const string Desktop = "Microsoft.WindowsDesktop.App";

    [Fact]
    public void RequiredFrameworks_ReadsTheFrameworksList()
    {
        var frameworks = DotNetRuntimes.RequiredFrameworks("""
            {
              "runtimeOptions": {
                "tfm": "net10.0",
                "frameworks": [
                  { "name": "Microsoft.NETCore.App", "version": "10.0.0" },
                  { "name": "Microsoft.WindowsDesktop.App", "version": "10.0.0" }
                ]
              }
            }
            """);

        Assert.Equal(["Microsoft.NETCore.App", Desktop], frameworks.Select(framework => framework.Name));
        Assert.All(frameworks, framework => Assert.Equal(new Version(10, 0, 0), framework.Version));
        Assert.All(frameworks, framework => Assert.Equal("Minor", framework.RollForward));
    }

    [Fact]
    public void RequiredFrameworks_ReadsASingleFrameworkAndItsRollForward()
    {
        var frameworks = DotNetRuntimes.RequiredFrameworks("""
            { "runtimeOptions": { "rollForward": "LatestMajor", "framework": { "name": "Microsoft.NETCore.App", "version": "9.0.0-preview.3" } } }
            """);

        var framework = Assert.Single(frameworks);
        Assert.Equal(new Version(9, 0, 0), framework.Version);
        Assert.Equal("LatestMajor", framework.RollForward);
    }

    [Fact]
    public void RequiredFrameworks_IsEmptyForASelfContainedProgram()
    {
        var frameworks = DotNetRuntimes.RequiredFrameworks("""
            { "runtimeOptions": { "includedFrameworks": [ { "name": "Microsoft.NETCore.App", "version": "10.0.15" } ] } }
            """);

        Assert.Empty(frameworks);
    }

    [Fact]
    public void RequiredFrameworks_ThrowsForTextThatIsNotJson() =>
        Assert.ThrowsAny<JsonException>(() => DotNetRuntimes.RequiredFrameworks("not json"));

    [Theory]
    [InlineData("10.0.0", "Minor", "10.0.15", true)]
    [InlineData("10.0.0", "Minor", "10.2.1", true)]
    [InlineData("10.0.0", "Minor", "11.0.0", false)]
    [InlineData("10.1.0", "Minor", "10.0.15", false)]
    [InlineData("10.0.0", "Major", "11.0.0", true)]
    [InlineData("10.0.0", "LatestMajor", "9.0.5", false)]
    [InlineData("10.0.3", "LatestPatch", "10.0.15", true)]
    [InlineData("10.0.3", "LatestPatch", "10.1.0", false)]
    [InlineData("10.0.3", "Disable", "10.0.3", true)]
    [InlineData("10.0.3", "Disable", "10.0.4", false)]
    [InlineData("10.0", "Minor", "10.0.0", true)]
    public void IsSatisfiedBy_FollowsTheRollForwardRule(string wanted, string rollForward, string installed, bool expected)
    {
        var framework = new DotNetFramework(Desktop, Version.Parse(wanted), rollForward);

        Assert.Equal(expected, DotNetRuntimes.IsSatisfiedBy(framework, [Version.Parse(installed)]));
    }

    [Fact]
    public void IsSatisfiedBy_IsFalseWithNothingInstalled() =>
        Assert.False(DotNetRuntimes.IsSatisfiedBy(new DotNetFramework(Desktop, new Version(10, 0, 0)), []));

    [Fact]
    public void FirstMissing_LooksInEveryRoot()
    {
        var required = new[] { new DotNetFramework(Desktop, new Version(10, 0, 0)) };
        IEnumerable<Version> Installed(string root, string name) =>
            root == @"D:\dotnet" ? [new Version(10, 0, 15)] : [];

        Assert.Null(DotNetRuntimes.FirstMissing(required, [@"C:\Program Files\dotnet", @"D:\dotnet"], Installed));
        Assert.Equal(required[0], DotNetRuntimes.FirstMissing(required, [@"C:\Program Files\dotnet"], Installed));
    }

    [Fact]
    public void FirstMissingFor_ReadsTheRuntimeConfigBesideTheExecutableAndTheSharedFolders()
    {
        var folder = Directory.CreateTempSubdirectory("glassledge-dotnet-").FullName;
        try
        {
            var plugin = Path.Combine(folder, "plugin");
            var root = Path.Combine(folder, "dotnet");
            Directory.CreateDirectory(plugin);
            Directory.CreateDirectory(Path.Combine(root, "shared", "Microsoft.NETCore.App", "10.0.15"));
            File.WriteAllText(Path.Combine(plugin, "Clock.runtimeconfig.json"), """
                { "runtimeOptions": { "frameworks": [
                  { "name": "Microsoft.NETCore.App", "version": "10.0.0" },
                  { "name": "Microsoft.WindowsDesktop.App", "version": "10.0.0" } ] } }
                """);
            var exe = Path.Combine(plugin, "Clock.exe");

            Assert.Equal(Desktop, DotNetRuntimes.FirstMissingFor(exe, [root])?.Name);

            Directory.CreateDirectory(Path.Combine(root, "shared", Desktop, "10.0.15"));
            Directory.CreateDirectory(Path.Combine(root, "shared", Desktop, "11.0.0-preview.1"));
            Assert.Null(DotNetRuntimes.FirstMissingFor(exe, [root]));
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void FirstMissingFor_IsNullWhenThereIsNoRuntimeConfig() =>
        Assert.Null(DotNetRuntimes.FirstMissingFor(Path.Combine(Path.GetTempPath(), "no-such-plugin", "Plugin.exe"), []));

    [Fact]
    public void InstalledVersions_SkipsPreReleaseFolders()
    {
        var root = Directory.CreateTempSubdirectory("glassledge-dotnet-").FullName;
        try
        {
            Directory.CreateDirectory(Path.Combine(root, "shared", Desktop, "10.0.15"));
            Directory.CreateDirectory(Path.Combine(root, "shared", Desktop, "11.0.0-rc.2"));

            Assert.Equal([new Version(10, 0, 15)], DotNetRuntimes.InstalledVersions(root, Desktop));
            Assert.Empty(DotNetRuntimes.InstalledVersions(root, "Microsoft.AspNetCore.App"));
        }
        finally
        {
            Directory.Delete(root, recursive: true);
        }
    }

    [Theory]
    [InlineData(Desktop, ".NET Desktop Runtime 10.0", "https://aka.ms/dotnet/10.0/windowsdesktop-runtime-win-x64.exe")]
    [InlineData("Microsoft.AspNetCore.App", "ASP.NET Core Runtime 10.0", "https://aka.ms/dotnet/10.0/aspnetcore-runtime-win-x64.exe")]
    [InlineData("Microsoft.NETCore.App", ".NET Runtime 10.0", "https://aka.ms/dotnet/10.0/dotnet-runtime-win-x64.exe")]
    [InlineData("Some.Other.App", "Some.Other.App 10.0", "https://dotnet.microsoft.com/download/dotnet/10.0")]
    public void DisplayNameAndInstaller_NameTheRuntimeAndMicrosoftsLink(string name, string displayName, string uri)
    {
        var framework = new DotNetFramework(name, new Version(10, 0, 4));

        Assert.Equal(displayName, framework.DisplayName);
        Assert.Equal(new Uri(uri), framework.InstallerUri);
    }

    [Fact]
    public void FrameworkMissingExitCode_IsTheHostsCode() =>
        Assert.Equal(-2147450730, DotNetRuntimes.FrameworkMissingExitCode);
}
