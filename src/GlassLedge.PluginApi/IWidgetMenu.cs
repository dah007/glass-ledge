using System.Windows.Controls;

namespace GlassLedge.PluginApi;

/// <summary>
/// Optional. When the element a plugin returns from <see cref="IWidgetPlugin.CreateBody"/> also implements this
/// interface, GlassLedge puts the plugin's own items at the top of that pane's right-click menu, above a
/// separator and the app's items (Size, Layer, Remove pane and the rest).
/// <para>
/// Added within contract version 1: older GlassLedge versions simply don't show the items, so a plugin that
/// uses it still loads everywhere.
/// </para>
/// </summary>
public interface IWidgetMenu
{
    /// <summary>
    /// Called on the UI thread every time the pane's menu opens. Return new items each time (a menu item can
    /// only sit in one menu), or none to add nothing. Handle each item's <c>Click</c> yourself.
    /// </summary>
    IEnumerable<MenuItem> CreateMenuItems();
}
