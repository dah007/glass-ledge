namespace GlassLedge.PluginApi;

/// <summary>
/// A widget's size tier: Small, Medium, Large or Extra large — the same choice folder widgets have.
/// A separate type from <c>GlassLedge.Core.Models.WidgetSize</c> on purpose: the plugin contract
/// (<see cref="GlassLedge.PluginApi"/>) stays small and stable on its own, with no reference to
/// <c>GlassLedge.Core</c> and nothing of Core's surface visible to plugin code. GlassLedge converts
/// between the two at the one place they meet (<c>PluginWidgetContext</c>, in the app).
/// </summary>
public enum WidgetSize
{
    /// <summary>The smallest tier.</summary>
    Small,

    /// <summary>The default tier.</summary>
    Medium,

    /// <summary>Larger than <see cref="Medium"/>.</summary>
    Large,

    /// <summary>The largest tier.</summary>
    ExtraLarge,
}
