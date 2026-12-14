using GlassLedge.Core.Models;

namespace GlassLedge.Core.Services;

/// <summary>
/// Plugins that were merged into another one. Their saved widgets are moved to the plugin that replaced
/// them when settings load, so nobody loses a pane: Orbit clock and Dial clock became faces of Clock.
/// </summary>
public static class RenamedPlugins
{
    /// <summary>Old plugin id to the id that replaced it.</summary>
    public static readonly IReadOnlyDictionary<string, string> Map = new Dictionary<string, string>(StringComparer.Ordinal)
    {
        ["orbit-clock"] = "clock",
        ["dial-clock"] = "clock",
    };

    /// <summary>
    /// Moves every widget of a merged plugin to its replacement, remembering the old id in
    /// <see cref="PluginWidgetSettings.RenamedFrom"/>. Returns true if anything changed, so the caller saves.
    /// </summary>
    public static bool Apply(AppSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        var changed = false;
        foreach (var widget in settings.PluginWidgets)
        {
            if (Map.TryGetValue(widget.PluginId, out var replacement))
            {
                widget.RenamedFrom = widget.PluginId;
                widget.PluginId = replacement;
                changed = true;
            }
        }

        return changed;
    }
}
