using GlassLedge.Core.Models;
using GlassLedge.Core.Services;

namespace GlassLedge.Tests;

public sealed class PluginSizesTests
{
    private static PluginManifest Manifest(PluginSize? size = null, Dictionary<WidgetSize, PluginSize>? sizes = null) =>
        new("p", "P", "1", null, null, 2, "P.exe", size, PluginChrome.Glass, sizes);

    [Fact]
    public void DefaultTiers_FitTheManifestLimits()
    {
        foreach (var size in PluginSizes.DefaultTiers.Values)
        {
            Assert.InRange(size.Width, PluginManifestReader.MinWidth, PluginManifestReader.MaxWidth);
            Assert.InRange(size.Height, PluginManifestReader.MinHeight, PluginManifestReader.MaxHeight);
        }

        Assert.Equal(Enum.GetValues<WidgetSize>().Length, PluginSizes.DefaultTiers.Count);
    }

    [Fact]
    public void Tiers_UseThePluginsOwnSizeWhereItListsOne_AndTheDefaultElsewhere()
    {
        var manifest = Manifest(sizes: new() { [WidgetSize.Large] = new(800, 310) });

        var tiers = PluginSizes.Tiers(manifest, WidgetSize.Large);

        Assert.Equal(4, tiers.Count);
        Assert.Equal(new PluginSize(800, 310), tiers.Single(t => t.Tier == WidgetSize.Large).Size);
        Assert.Equal(PluginSizes.DefaultTiers[WidgetSize.Small], tiers.Single(t => t.Tier == WidgetSize.Small).Size);
        Assert.True(tiers.Single(t => t.Tier == WidgetSize.Large).IsCurrent);
        Assert.Single(tiers, t => t.IsCurrent);
    }

    [Fact]
    public void Current_IsMediumForAResizablePluginThatHasNoChoiceYet()
    {
        var manifest = Manifest(sizes: new() { [WidgetSize.Medium] = new(600, 230) });

        Assert.Equal(new PluginSize(600, 230), PluginSizes.Current(manifest, chosen: null));
        Assert.Equal(WidgetSize.Medium, PluginSizes.CurrentTier(manifest, chosen: null));
    }

    [Fact]
    public void Current_IsTheFixedSizeForAPluginWithoutSizes_AndIgnoresAnySavedTier()
    {
        var manifest = Manifest(size: new(320, 40));

        Assert.False(PluginSizes.IsResizable(manifest));
        Assert.Equal(new PluginSize(320, 40), PluginSizes.Current(manifest, WidgetSize.Large));
        Assert.Null(PluginSizes.CurrentTier(manifest, WidgetSize.Large));
    }

    [Fact]
    public void Current_FallsBackToTheDefaultSizeWhenThePluginGivesNone()
    {
        Assert.Equal(PluginManifestReader.DefaultSize, PluginSizes.Current(Manifest(), chosen: null));
    }
}
