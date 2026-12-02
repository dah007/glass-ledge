using GlassLedge.Core.Models;

namespace GlassLedge.Tests;

public sealed class PluginChromeTests
{
    [Theory]
    [InlineData(PluginChrome.Glass, false, false)]
    [InlineData(PluginChrome.Glass, true, false)]
    [InlineData(PluginChrome.None, false, true)]
    [InlineData(PluginChrome.None, true, false)]
    public void IsChromeless_IsTrueOnlyForNoneChromeWithoutHighContrast(
        PluginChrome chrome, bool highContrast, bool expected)
    {
        Assert.Equal(expected, chrome.IsChromeless(highContrast));
    }
}
