using GlassLedge.Plugins.SearchBox;

namespace GlassLedge.Plugins.Tests;

public sealed class SearchUrlTests
{
    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void For_ReturnsNullWhenThereIsNothingToSearch(string? text)
    {
        Assert.Null(SearchUrl.For(text));
    }

    [Fact]
    public void For_TrimsAndEscapesTheQuery()
    {
        Assert.Equal(SearchUrl.Template + "glass%20ledge", SearchUrl.For("  glass ledge  "));
    }

    [Fact]
    public void For_EscapesCharactersThatCouldChangeTheAddress()
    {
        var url = SearchUrl.For("a&b=c#d?e");

        Assert.Equal(SearchUrl.Template + "a%26b%3Dc%23d%3Fe", url);
    }

    [Fact]
    public void For_CutsOverlongQueries()
    {
        var url = SearchUrl.For(new string('x', SearchUrl.MaxLength + 100));

        Assert.Equal(SearchUrl.Template.Length + SearchUrl.MaxLength, url!.Length);
    }

    [Fact]
    public void Template_IsAWebAddress()
    {
        Assert.StartsWith("https://", SearchUrl.Template);
    }

    [Fact]
    public void TemplateFor_MapsEachProviderToItsEngine()
    {
        Assert.Equal("https://www.google.com/search?q=", SearchUrl.TemplateFor(SearchProvider.Google));
        Assert.Equal("https://www.bing.com/search?q=", SearchUrl.TemplateFor(SearchProvider.Bing));
        Assert.Equal("https://search.yahoo.com/search?p=", SearchUrl.TemplateFor(SearchProvider.Yahoo));
        Assert.Equal(SearchUrl.Template, SearchUrl.TemplateFor(SearchProvider.DuckDuckGo));
    }

    [Fact]
    public void For_UsesTheGivenProviderInsteadOfTheDefault()
    {
        Assert.Equal(SearchUrl.TemplateFor(SearchProvider.Google) + "cats", SearchUrl.For("cats", SearchProvider.Google));
    }

    [Fact]
    public void DisplayName_KeepsTheExclamationPointOnYahoo()
    {
        Assert.Equal("Yahoo!", SearchUrl.DisplayName(SearchProvider.Yahoo));
        Assert.Equal("Google", SearchUrl.DisplayName(SearchProvider.Google));
        Assert.Equal("Bing", SearchUrl.DisplayName(SearchProvider.Bing));
        Assert.Equal("DuckDuckGo", SearchUrl.DisplayName(SearchProvider.DuckDuckGo));
    }
}
