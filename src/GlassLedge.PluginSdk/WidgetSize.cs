namespace GlassLedge.PluginSdk;

/// <summary>
/// A widget's size tier: Small, Medium, Large or Extra large — the same choice folder widgets have. In the
/// GraphQL API these are <c>SMALL</c>, <c>MEDIUM</c>, <c>LARGE</c> and <c>EXTRA_LARGE</c>.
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
