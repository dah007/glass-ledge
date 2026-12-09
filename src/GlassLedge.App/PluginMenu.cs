using System.Windows;
using System.Windows.Controls;

namespace GlassLedge.App;

/// <summary>
/// The "Add pane" menu, shared by the tray menu, every pane's right-click menu and the manager window's Add pane
/// button: what kind of pane first (a folder, then one entry per plugin), so a new kind is just one more line.
/// </summary>
internal static class PluginMenu
{
    /// <summary>
    /// Fills the menu just before it is shown: "Folder…" (which asks for the folder), then one entry per plugin
    /// found when plugins are on; when they are off, a single entry that opens the General page of the manager
    /// window, so the way to turn them on is right there. Takes a submenu or a whole context menu.
    /// </summary>
    internal static void Fill(ItemsControl parent, App app)
    {
        ArgumentNullException.ThrowIfNull(parent);
        ArgumentNullException.ThrowIfNull(app);

        parent.Items.Clear();
        parent.Items.Add(Entry("Folder…", "Show a folder's files and folders on the desktop.", (_, _) => app.AddWidget()));
        parent.Items.Add(new Separator());

        if (!app.Plugins.Enabled)
        {
            parent.Items.Add(Entry("Turn on plugins…", null, (_, _) => app.ShowManager(section: ManagerSection.General)));
            return;
        }

        if (app.Plugins.Available.Count == 0)
        {
            parent.Items.Add(new MenuItem { Header = "No plugins found", IsEnabled = false });
            return;
        }

        foreach (var plugin in app.Plugins.Available)
        {
            var id = plugin.Manifest.Id;
            parent.Items.Add(Entry(plugin.Manifest.Name, plugin.Manifest.Description, (_, _) => app.Plugins.Add(id)));
        }
    }

    internal static MenuItem Entry(string text, string? toolTip, RoutedEventHandler onClick)
    {
        // Underscores mark access keys in WPF menu headers; double them so names show as written.
        var item = new MenuItem { Header = text.Replace("_", "__", StringComparison.Ordinal), ToolTip = toolTip };
        item.Click += onClick;
        return item;
    }
}
