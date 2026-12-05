using GlassLedge.Core.Models;
using GlassLedge.Core.Services;

namespace GlassLedge.Tests;

public sealed class PluginManifestReaderTests
{
    private const string Valid = """
        {
          "id": "search-box", "name": "Search box", "version": "1.0.0",
          "apiVersion": 2, "executable": "SearchBox.exe"
        }
        """;

    [Fact]
    public void Parse_AcceptsAMinimalManifest()
    {
        var result = PluginManifestReader.Parse(Valid);

        Assert.True(result.IsValid);
        Assert.Equal("search-box", result.Manifest!.Id);
        Assert.Equal("SearchBox.exe", result.Manifest.Executable);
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
        var json = Valid.Replace("\"executable\": \"SearchBox.exe\"", "\"executable\": \"SearchBox.exe\", \"chrome\": \"none\"");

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
        var json = Valid.Replace("\"executable\": \"SearchBox.exe\"", """
            "executable": "SearchBox.exe",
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
    public void Parse_AcceptsSizesListingOnlySomeTiers()
    {
        // The tiers left out use GlassLedge's defaults (PluginSizes.DefaultTiers): "both, plugin overrides".
        var json = Valid.Replace("\"executable\": \"SearchBox.exe\"", """
            "executable": "SearchBox.exe",
            "sizes": { "large": { "width": 800, "height": 310 } }
            """);

        var result = PluginManifestReader.Parse(json);

        Assert.True(result.IsValid, string.Join(" ", result.Errors));
        Assert.Single(result.Manifest!.Sizes!);
        Assert.Equal(new PluginSize(800, 310), result.Manifest.Sizes![WidgetSize.Large]);
    }

    [Fact]
    public void Parse_RejectsAnUnknownSizesTier()
    {
        var json = Valid.Replace("\"executable\": \"SearchBox.exe\"", """
            "executable": "SearchBox.exe",
            "sizes": { "huge": { "width": 800, "height": 310 } }
            """);

        var result = PluginManifestReader.Parse(json);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("\"huge\""));
    }

    [Fact]
    public void Parse_RejectsAnEmptySizesObject()
    {
        var json = Valid.Replace("\"executable\": \"SearchBox.exe\"", "\"executable\": \"SearchBox.exe\", \"sizes\": {}");

        var result = PluginManifestReader.Parse(json);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("at least one tier"));
    }

    [Fact]
    public void Parse_RejectsASizesTierOutOfBounds()
    {
        var json = Valid.Replace("\"executable\": \"SearchBox.exe\"", """
            "executable": "SearchBox.exe",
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
        var json = Valid.Replace("\"executable\": \"SearchBox.exe\"",
            "\"executable\": \"SearchBox.exe\", \"size\": { \"width\": 980, \"height\": 390 }");

        var result = PluginManifestReader.Parse(json);

        Assert.True(result.IsValid, string.Join(" ", result.Errors));
        Assert.Equal(1000, PluginManifestReader.MaxWidth);
        Assert.Equal(420, PluginManifestReader.MaxHeight);
    }

    [Fact]
    public void Parse_RejectsAnInvalidChromeValue()
    {
        var json = Valid.Replace("\"executable\": \"SearchBox.exe\"", "\"executable\": \"SearchBox.exe\", \"chrome\": \"bogus\"");

        var result = PluginManifestReader.Parse(json);

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("\"chrome\""));
    }

    [Fact]
    public void Parse_AllowsCommentsAndTrailingCommas()
    {
        const string json = """
            // a comment
            { "id": "a", "name": "A", "version": "1", "apiVersion": 2, /* inline */
              "executable": "A.exe", "size": { "width": 200, "height": 50, }, }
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
    [InlineData("SearchBox.dll")]
    [InlineData("sub/SearchBox.exe")]
    [InlineData("sub\\\\SearchBox.exe")]
    [InlineData("..\\\\SearchBox.exe")]
    [InlineData("C:\\\\x\\\\SearchBox.exe")]
    public void Parse_RejectsExecutablesThatAreNotAPlainExeName(string executable)
    {
        var result = PluginManifestReader.Parse(Valid.Replace("SearchBox.exe", executable));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("\"executable\""));
    }

    [Fact]
    public void Parse_RejectsANewerApiVersionWithAnUpdateHint()
    {
        var result = PluginManifestReader.Parse(Valid.Replace("\"apiVersion\": 2", "\"apiVersion\": 3"));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("Update GlassLedge"));
    }

    [Fact]
    public void Parse_RefusesAnInProcessVersion1PluginInPlainWords()
    {
        var result = PluginManifestReader.Parse(Valid.Replace("\"apiVersion\": 2", "\"apiVersion\": 1"));

        Assert.False(result.IsValid);
        Assert.Contains(result.Errors, error => error.Contains("separate programs") && error.Contains("author"));
    }

    [Theory]
    [InlineData("\"id\": \"search-box\",")]
    [InlineData("\"name\": \"Search box\",")]
    [InlineData("\"version\": \"1.0.0\",")]
    [InlineData("\"apiVersion\": 2,")]
    [InlineData(", \"executable\": \"SearchBox.exe\"")]
    public void Parse_ReportsMissingRequiredFields(string text)
    {
        var result = PluginManifestReader.Parse(Valid.Replace(text, ""));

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
}
