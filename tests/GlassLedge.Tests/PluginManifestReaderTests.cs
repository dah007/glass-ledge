using GlassLedge.Core.Models;
using GlassLedge.Core.Services;

namespace GlassLedge.Tests;

public sealed class PluginManifestReaderTests
{
    private const string Valid = """
        {
          "id": "search-box", "name": "Search box", "version": "1.0.0",
          "apiVersion": 1, "entry": "SearchBox.dll", "entryType": "A.B.C"
        }
        """;

    [Fact]
    public void Parse_AcceptsAMinimalManifest()
    {
        var result = PluginManifestReader.Parse(Valid);

        Assert.True(result.IsValid);
        Assert.Equal("search-box", result.Manifest!.Id);
        Assert.Equal("SearchBox.dll", result.Manifest.Entry);
        Assert.Null(result.Manifest.Size);
    }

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

    [Fact]
    public void Parse_RejectsAnInvalidChromeValue()
    {
        var json = Valid.Replace("\"entryType\": \"A.B.C\"", "\"entryType\": \"A.B.C\", \"chrome\": \"bogus\"");

        var result = PluginManifestReader.Parse(json);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("\"chrome\""));
    }

    [Fact]
    public void Parse_AllowsCommentsAndTrailingCommas()
    {
        const string json = """
            // a comment
            { "id": "a", "name": "A", "version": "1", "apiVersion": 1, /* inline */
              "entry": "A.dll", "entryType": "A.A", "size": { "width": 200, "height": 50, }, }
            """;

        var result = PluginManifestReader.Parse(json);

        Assert.True(result.IsValid, string.Join(" ", result.Errors));
        Assert.Equal(200, result.Manifest!.Size!.Width);
        Assert.Equal(50, result.Manifest.Size.Height);
    }

    [Theory]
    [InlineData("Search-Box")]
    [InlineData("search_box")]
    [InlineData("-search")]
    [InlineData("search--box")]
    [InlineData("search box")]
    public void Parse_RejectsBadIds(string id)
    {
        var result = PluginManifestReader.Parse(Valid.Replace("search-box", id));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("\"id\""));
    }

    [Theory]
    [InlineData("SearchBox.exe")]
    [InlineData("sub/SearchBox.dll")]
    [InlineData("sub\\\\SearchBox.dll")]
    [InlineData("..\\\\SearchBox.dll")]
    [InlineData("C:\\\\x\\\\SearchBox.dll")]
    public void Parse_RejectsEntriesThatAreNotAPlainDllName(string entry)
    {
        var result = PluginManifestReader.Parse(Valid.Replace("SearchBox.dll", entry));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("\"entry\""));
    }

    [Fact]
    public void Parse_RejectsANewerApiVersionWithAnUpdateHint()
    {
        var result = PluginManifestReader.Parse(Valid.Replace("\"apiVersion\": 1", "\"apiVersion\": 2"));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("Update GlassLedge"));
    }

    [Theory]
    [InlineData("\"id\": \"search-box\",")]
    [InlineData("\"name\": \"Search box\",")]
    [InlineData("\"version\": \"1.0.0\",")]
    [InlineData("\"apiVersion\": 1,")]
    [InlineData("\"entry\": \"SearchBox.dll\",")]
    public void Parse_ReportsMissingRequiredFields(string line)
    {
        var result = PluginManifestReader.Parse(Valid.Replace(line, ""));

        Assert.False(result.IsValid);
    }

    [Theory]
    [InlineData(119, 40)]
    [InlineData(1001, 40)]
    [InlineData(320, 23)]
    [InlineData(320, 421)]
    public void Parse_RejectsSizesOutsideTheLimits(double width, double height)
    {
        var json = Valid.TrimEnd().TrimEnd('}') + $", \"size\": {{ \"width\": {width}, \"height\": {height} }} }}";

        Assert.False(PluginManifestReader.Parse(json).IsValid);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("")]
    public void Parse_RefusesAnythingThatIsNotAnObject(string json)
    {
        var result = PluginManifestReader.Parse(json);

        Assert.False(result.IsValid);
        Assert.NotEmpty(result.Errors);
    }

    [Fact]
    public void Parse_CollectsEveryProblemAtOnce()
    {
        var result = PluginManifestReader.Parse("{ \"id\": \"BAD\", \"apiVersion\": 9 }");

        Assert.True(result.Errors.Count >= 4);
    }

    /// <summary>
    /// Every plugin.json this repo ships must actually pass its own rules (width/height bounds and the rest).
    /// A manifest that fails this check is silently dropped from "Add pane" at runtime with no error shown, so
    /// this is the only thing that catches it before release (see plugins/weather/plugin.json's extraLarge,
    /// which once declared height 465 against a documented 420 ceiling).
    /// </summary>
    [Fact]
    public void EveryShippedPluginManifest_IsValid()
    {
        var pluginsDir = Path.Combine(RepoRoot(), "plugins");
        var checkedAny = false;

        foreach (var folder in Directory.EnumerateDirectories(pluginsDir))
        {
            var manifestPath = Path.Combine(folder, "plugin.json");
            if (!File.Exists(manifestPath))
            {
                continue;
            }

            checkedAny = true;
            var result = PluginManifestReader.Parse(File.ReadAllText(manifestPath));
            Assert.True(result.IsValid, $"{manifestPath}: {string.Join(" ", result.Errors)}");
        }

        Assert.True(checkedAny, $"No plugin.json files were found under {pluginsDir}.");
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "GlassLedge.slnx")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new InvalidOperationException("GlassLedge.slnx not found above the test binaries.");
    }
}
