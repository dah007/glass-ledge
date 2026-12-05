namespace GlassLedge.PluginSdk;

/// <summary>The person chose one of the plugin's own menu items.</summary>
public sealed class MenuItemClickedEventArgs(string id) : EventArgs
{
    /// <summary>The id the plugin gave the item in <see cref="MenuItemInput"/>.</summary>
    public string Id { get; } = id;
}

/// <summary>
/// One widget's connection to GlassLedge, as a plugin's contents see it. <see cref="PluginApp.Run"/> creates
/// it and passes it to your <c>createBody</c> function. Events are raised on the UI thread.
/// <para>
/// Everything here is a call to GlassLedge's GraphQL API (docs/plugins/graphql-api.md); <see cref="Client"/>
/// reaches the rest of it.
/// </para>
/// </summary>
public interface IWidgetSession
{
    /// <summary>The <c>id</c> from the plugin's plugin.json.</summary>
    string PluginId { get; }

    /// <summary>Identifies this widget. Stable across restarts, so it can key per-widget data.</summary>
    Guid WidgetId { get; }

    /// <summary>The widget's current size tier, or null if its plugin doesn't list <c>sizes</c> in plugin.json.</summary>
    WidgetSize? Size { get; }

    /// <summary>The raw GraphQL client, for API calls this interface doesn't wrap. Null in tests.</summary>
    GlassLedgeClient? Client { get; }

    /// <summary>
    /// Asks GlassLedge to open a web address (http or https only) in the person's default browser.
    /// Returns false when the address isn't a web address or the browser couldn't be started.
    /// </summary>
    Task<bool> OpenUriAsync(Uri uri);

    /// <summary>
    /// Sets the widget's own right-click menu items (the API's <c>mergeMenu</c>). With
    /// <paramref name="includeDefault"/> true they come first, followed by GlassLedge's menu (Color…, Size,
    /// Layer, Remove widget…); false shows only yours. Choosing one raises <see cref="MenuItemClicked"/>.
    /// Call again to change them; an empty list goes back to GlassLedge's menu alone.
    /// </summary>
    /// <returns>The merged menu, as the person will see it.</returns>
    Task<IReadOnlyList<MenuItem>> MergeMenuAsync(IReadOnlyList<MenuItemInput> items, bool includeDefault);

    /// <summary>Raised when the widget is removed, plugins are turned off or GlassLedge exits. Release anything you hold.</summary>
    event EventHandler? Closed;

    /// <summary>Raised when the person changes the widget's size from the right-click menu.</summary>
    event EventHandler? SizeChanged;

    /// <summary>Raised when the person chooses one of the items added with <see cref="MergeMenuAsync"/>.</summary>
    event EventHandler<MenuItemClickedEventArgs>? MenuItemClicked;
}
