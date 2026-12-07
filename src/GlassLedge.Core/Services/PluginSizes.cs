using GlassLedge.Core.Models;

namespace GlassLedge.Core.Services;

/// <summary>One size tier as the plugin API reports it: the tier, its contents size, and whether it is the current one.</summary>
public sealed record PluginSizeTier(WidgetSize Tier, PluginSize Size, bool IsCurrent);

/// <summary>
/// Works out a plugin widget's size tiers. GlassLedge has one default contents size per tier; a plugin's
/// <c>sizes</c> in plugin.json replaces any of them, tier by tier ("both, plugin overrides").
/// </summary>
public static class PluginSizes
{
    /// <summary>
    /// GlassLedge's own contents sizes for plugin widgets, used for every tier a plugin doesn't list. Each fits
    /// inside the limits in <see cref="PluginManifestReader"/> (width 120–1000, height 24–420).
    /// </summary>
    public static IReadOnlyDictionary<WidgetSize, PluginSize> DefaultTiers { get; } = new Dictionary<WidgetSize, PluginSize>
    {
        [WidgetSize.Small] = new(160, 80),
        [WidgetSize.Medium] = new(320, 160),
        [WidgetSize.Large] = new(480, 240),
        [WidgetSize.ExtraLarge] = new(640, 320),
    };

    /// <summary>True when the widget gets a Size menu: only for a plugin that lists <c>sizes</c>.</summary>
    public static bool IsResizable(PluginManifest manifest) => manifest.Sizes is not null;

    /// <summary>All four tiers, in order, with the plugin's own sizes in place of the defaults.</summary>
    public static IReadOnlyList<PluginSizeTier> Tiers(PluginManifest manifest, WidgetSize? current)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        return Enum.GetValues<WidgetSize>()
            .Select(tier => new PluginSizeTier(tier, SizeFor(manifest, tier), current == tier))
            .ToList();
    }

    /// <summary>The contents size for one tier: the plugin's own if it lists the tier, GlassLedge's default otherwise.</summary>
    public static PluginSize SizeFor(PluginManifest manifest, WidgetSize tier)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        return manifest.Sizes is { } sizes && sizes.TryGetValue(tier, out var own) ? own : DefaultTiers[tier];
    }

    /// <summary>
    /// The size the widget's contents have right now. A resizable plugin uses its current tier (Medium until the
    /// person picks one); any other plugin has its single fixed <c>size</c>, or <see cref="PluginManifestReader.DefaultSize"/>.
    /// </summary>
    public static PluginSize Current(PluginManifest manifest, WidgetSize? chosen)
    {
        ArgumentNullException.ThrowIfNull(manifest);
        return IsResizable(manifest)
            ? SizeFor(manifest, chosen ?? WidgetSize.Medium)
            : manifest.Size ?? PluginManifestReader.DefaultSize;
    }

    /// <summary>The tier the widget is on: its chosen tier (Medium by default) when resizable, null otherwise.</summary>
    public static WidgetSize? CurrentTier(PluginManifest manifest, WidgetSize? chosen) =>
        IsResizable(manifest) ? chosen ?? WidgetSize.Medium : null;
}
