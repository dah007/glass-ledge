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

    [Theory]
    // Built with a card (cardRemovedAtConstruction: false) — never shows fixed text, regardless of HC now.
    [InlineData(false, false, false)]
    [InlineData(false, true, false)]
    // Built with no card (cardRemovedAtConstruction: true) — fixed text only while HC stays off now.
    [InlineData(true, false, true)]
    [InlineData(true, true, false)]
    public void UsesFixedTextNow_OnlyWhenBuiltWithNoCardAndHighContrastIsStillOff(
        bool cardRemovedAtConstruction, bool highContrastNow, bool expected)
    {
        Assert.Equal(expected, PluginChromeExtensions.UsesFixedTextNow(cardRemovedAtConstruction, highContrastNow));
    }
}
