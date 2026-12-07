namespace GlassLedge.Core.Models;

/// <summary>The size of a plugin widget's contents, in device-independent pixels. The glass is added around it.</summary>
public sealed record PluginSize(double Width, double Height);

/// <summary>Whether a plugin widget sits in GlassLedge's glass card, or draws directly on the desktop.</summary>
public enum PluginChrome
{
    /// <summary>The normal card: tint, border, gloss. The default.</summary>
    Glass,

    /// <summary>No card at all outside Windows High Contrast, which always wins — see <see cref="PluginChromeExtensions.IsChromeless"/>.</summary>
    None,
}

/// <summary>Where GlassLedge decides whether a <see cref="PluginChrome"/> choice actually removes the card.</summary>
public static class PluginChromeExtensions
{
    /// <summary>
    /// True only for <see cref="PluginChrome.None"/> while Windows High Contrast is off. High Contrast
    /// always overrides a plugin's chrome choice, the same way it overrides every widget's custom colour.
    /// </summary>
    public static bool IsChromeless(this PluginChrome chrome, bool highContrast) =>
        chrome == PluginChrome.None && !highContrast;

    /// <summary>
    /// Whether a widget whose card was already decided at construction should still show its fixed
    /// (non-system) text colour right now. A widget built with no card (<paramref name="cardRemovedAtConstruction"/>)
    /// keeps that fixed colour only while High Contrast stays off; once HC turns on, the system's own
    /// colours take over, even though the card's own geometry stays fixed. A widget built *with* a card
    /// never uses a fixed colour, whatever High Contrast does later.
    /// </summary>
    public static bool UsesFixedTextNow(bool cardRemovedAtConstruction, bool highContrastNow) =>
        cardRemovedAtConstruction && !highContrastNow;
}

/// <summary>
/// What a plugin's plugin.json says about it. Read before the plugin's program is ever started. See docs/plugins/manifest.md.
/// </summary>
/// <param name="Id">Lower-case letters, digits and single hyphens; the same as the plugin's folder name.</param>
/// <param name="Name">What menus call the plugin.</param>
/// <param name="Version">The plugin's own version.</param>
/// <param name="Description">One line shown as a tooltip in the Add plugin widget menu.</param>
/// <param name="Author">Who made it.</param>
/// <param name="ApiVersion">The plugin contract the plugin was written for.</param>
/// <param name="Executable">The plugin's program (an .exe file name, in the plugin's folder). GlassLedge starts one copy per widget.</param>
/// <param name="Size">The widget's contents size; a default is used when missing.</param>
/// <param name="Chrome">Whether the widget sits in the glass card, or draws directly on the desktop. Default <see cref="PluginChrome.Glass"/>.</param>
/// <param name="Sizes">Box sizes for some or all <see cref="WidgetSize"/> tiers, turning on the widget's Size menu. Tiers left out use <see cref="Services.PluginSizes.DefaultTiers"/>. Null (the default) means no Size menu; <see cref="Size"/> is used instead.</param>
public sealed record PluginManifest(
    string Id,
    string Name,
    string Version,
    string? Description,
    string? Author,
    int ApiVersion,
    string Executable,
    PluginSize? Size,
    PluginChrome Chrome = PluginChrome.Glass,
    IReadOnlyDictionary<WidgetSize, PluginSize>? Sizes = null);
