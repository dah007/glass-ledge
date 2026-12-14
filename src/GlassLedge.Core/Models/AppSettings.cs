namespace GlassLedge.Core.Models;

/// <summary>
/// Root settings document saved to disk.
/// </summary>
public sealed class AppSettings
{
    public const int CurrentSchemaVersion = 1;

    /// <summary>Lets future versions migrate older settings files.</summary>
    public int SchemaVersion { get; set; } = CurrentSchemaVersion;

    public List<FolderWindowSettings> Windows { get; set; } = [];

    /// <summary>True when the user chose "Hide all" from the tray; widgets stay hidden across restarts.</summary>
    public bool WidgetsHidden { get; set; }

    /// <summary>
    /// Which widget is in front of which, as widget ids from the back of the stack to the front. Covers folder
    /// and plugin widgets alike; ids that no longer exist are ignored and widgets missing from it go in front.
    /// </summary>
    public List<Guid> LayerOrder { get; set; } = [];

    /// <summary>General page: clicking a folder tile opens it in a GlassLedge window instead of File Explorer.</summary>
    public bool OpenFoldersInPane { get; set; }

    /// <summary>General page: plugin code may run. Off by default, because a plugin is a program.</summary>
    public bool AllowPlugins { get; set; }

    /// <summary>General page: how rounded every pane's corners are, 0–40.</summary>
    public double PaneCornerRadius { get; set; } = 22;

    /// <summary>General page: ask for confirmation before installing a plugin zip. On by default.</summary>
    public bool WarnBeforePluginInstall { get; set; } = true;

    /// <summary>The plugin widgets the person added (position, colour, gloss). Kept even while plugins are off.</summary>
    public List<PluginWidgetSettings> PluginWidgets { get; set; } = [];
}
