namespace GlassLedge.App.Api;

/// <summary>
/// A request the app turned down, with a reason the plugin's author can act on. The API returns it as a GraphQL
/// error with this message.
/// </summary>
internal sealed class PluginApiException(string message) : Exception(message);

/// <summary>
/// What the GraphQL resolvers need from the app. <see cref="PluginManager"/> implements it, moving each call onto
/// the UI thread; the tests use a fake. Every <paramref name="widgetId"/>-taking call that changes something acts
/// only on the caller's own widget: the resolvers pass the id from the caller's token, never one the plugin sent.
/// </summary>
public interface IPluginApiHost
{
    /// <summary>The caller's widget, everything at once. Throws <see cref="PluginApiException"/> if it no longer exists.</summary>
    Task<WidgetInfo> GetWidgetAsync(Guid widgetId);

    /// <summary>GlassLedge's own right-click menu for the widget, before any plugin items are merged in.</summary>
    Task<IReadOnlyList<MenuItemInfo>> GetDefaultMenuAsync(Guid widgetId);

    Task<SizesInfo> GetSizesAsync(Guid widgetId);

    Task<ThemeInfo> GetThemeAsync(Guid widgetId);

    /// <summary>Where any widget is, folder or plugin. Null when there is no widget with that id.</summary>
    Task<PositionInfo?> GetPositionAsync(Guid widgetId);

    /// <summary>Every widget on the desktop, folder and plugin, in front-to-back order.</summary>
    Task<IReadOnlyList<WidgetSummary>> GetWidgetsAsync();

    /// <summary>Sets the widget's own menu items. Throws <see cref="PluginApiException"/> listing every problem with them.</summary>
    Task<IReadOnlyList<MenuItemInfo>> MergeMenuAsync(Guid widgetId, IReadOnlyList<MenuItemInput> items, bool includeDefault);

    /// <summary>Runs one of GlassLedge's default menu items by id, as if the person chose it. False for an unknown or disabled id.</summary>
    Task<bool> InvokeMenuItemAsync(Guid widgetId, string id);

    /// <summary>
    /// Takes charge of the widget's window: desktop layer, out of the taskbar and Alt+Tab, and its place in the
    /// stack. Throws <see cref="PluginApiException"/> unless the window belongs to the widget's own process.
    /// </summary>
    Task<WidgetInfo> RegisterWindowAsync(Guid widgetId, long hwnd);

    /// <summary>The person dragged the widget. GlassLedge keeps it on screen, saves it, and returns where it really is.</summary>
    Task<PositionInfo> ReportMoveAsync(Guid widgetId, double x, double y);

    /// <summary>Shows the widget's merged right-click menu at the mouse pointer.</summary>
    Task<bool> OpenMenuAsync(Guid widgetId);

    /// <summary>Opens a web address (http or https only) in the default browser.</summary>
    bool OpenUri(string uri);

    /// <summary>Puts every widget back in its saved front-to-back order.</summary>
    Task<bool> RestackAsync();
}
