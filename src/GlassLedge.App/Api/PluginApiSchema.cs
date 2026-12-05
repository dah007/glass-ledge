using GlassLedge.Core.Services;
using HotChocolate;
using HotChocolate.Execution;
using HotChocolate.Execution.Configuration;
using HotChocolate.Subscriptions;
using HotChocolate.Types;
using Microsoft.Extensions.DependencyInjection;

namespace GlassLedge.App.Api;

/// <summary>
/// The GraphQL schema of the plugin API, version 2 (docs/plugins/graphql-api.md). Every field acts as the caller:
/// the widget whose token came with the request, found in the request's global state under
/// <see cref="PluginApiSchema.CallerKey"/>. Nothing takes a widget id to change, so a plugin can only change its own widget.
/// </summary>
internal static class PluginApiSchema
{
    /// <summary>The global-state key holding the request's <see cref="PluginCaller"/>.</summary>
    internal const string CallerKey = "glassledge.caller";

    /// <summary>The subscription topic for one widget's events.</summary>
    internal static string Topic(Guid widgetId) => $"widget:{widgetId:N}";

    /// <summary>Adds the plugin API's types to a GraphQL server. Used by the real server and by the tests.</summary>
    internal static IRequestExecutorBuilder AddPluginApiSchema(this IRequestExecutorBuilder builder) =>
        builder
            .AddQueryType<PluginQuery>()
            .AddMutationType<PluginMutation>()
            .AddSubscriptionType<PluginSubscription>()
            .AddType<WidgetKind>()
            .AddInMemorySubscriptions()
            .ModifyRequestOptions(options => options.IncludeExceptionDetails = false)
            .AddErrorFilter<PluginApiErrorFilter>();

    /// <summary>The caller, or a GraphQL error if the request somehow arrived without one.</summary>
    internal static PluginCaller Caller(PluginCaller? caller) =>
        caller ?? throw new GraphQLException("This request has no plugin token.");
}

/// <summary>Turns a <see cref="PluginApiException"/> into a GraphQL error carrying its plain-words message.</summary>
internal sealed class PluginApiErrorFilter : IErrorFilter
{
    public IError OnError(IError error) =>
        error.Exception is PluginApiException refused
            ? error.WithMessage(refused.Message).WithCode("GLASSLEDGE_REFUSED").WithException(null)
            : error;
}

/// <summary>Reads: what the plugin can ask about its widget and the desktop.</summary>
[GraphQLName("Query")]
public sealed class PluginQuery
{
    [GraphQLDescription("The plugin API version this GlassLedge speaks. Plugins put the same number in `apiVersion` in plugin.json.")]
    public int ApiVersion => PluginManifestReader.SupportedApiVersion;

    [GraphQLDescription("The calling widget: position, sizes, theme, visibility and its merged menu, all at once.")]
    public Task<WidgetInfo> Me([GlobalState(PluginApiSchema.CallerKey)] PluginCaller? caller, [Service] IPluginApiHost host) =>
        host.GetWidgetAsync(PluginApiSchema.Caller(caller).WidgetId);

    [GraphQLDescription("Get-Menu: GlassLedge's own right-click menu for the calling widget (Color…, Glossy, Size, Layer, Remove widget, Add widget…, Preferences…, About, Exit), before the plugin's items are merged in. Run an item with `invokeMenuItem`.")]
    public Task<IReadOnlyList<MenuItemInfo>> Menu([GlobalState(PluginApiSchema.CallerKey)] PluginCaller? caller, [Service] IPluginApiHost host) =>
        host.GetDefaultMenuAsync(PluginApiSchema.Caller(caller).WidgetId);

    [GraphQLDescription("Get-Sizes: the size tiers on offer to the calling widget (GlassLedge's defaults, overridden by the plugin's own `sizes`) and which one it has.")]
    public Task<SizesInfo> Sizes([GlobalState(PluginApiSchema.CallerKey)] PluginCaller? caller, [Service] IPluginApiHost host) =>
        host.GetSizesAsync(PluginApiSchema.Caller(caller).WidgetId);

    [GraphQLDescription("Get-Position: where a widget is (x, y). Leave out `widgetId` for the calling widget; give one (from `widgets`) to read any other widget's position.")]
    public async Task<PositionInfo> Position(
        [GlobalState(PluginApiSchema.CallerKey)] PluginCaller? caller,
        [Service] IPluginApiHost host,
        Guid? widgetId = null)
    {
        var id = widgetId ?? PluginApiSchema.Caller(caller).WidgetId;
        _ = PluginApiSchema.Caller(caller); // reading another widget still needs a valid caller
        return await host.GetPositionAsync(id) ?? throw new PluginApiException($"There is no widget with the id {id}.");
    }

    [GraphQLDescription("The calling widget's glass colours. Also sent as THEME_CHANGED events whenever they change.")]
    public Task<ThemeInfo> Theme([GlobalState(PluginApiSchema.CallerKey)] PluginCaller? caller, [Service] IPluginApiHost host) =>
        host.GetThemeAsync(PluginApiSchema.Caller(caller).WidgetId);

    [GraphQLDescription("Every widget on the desktop, folder and plugin, front to back: ids, positions and sizes (read-only).")]
    public Task<IReadOnlyList<WidgetSummary>> Widgets([GlobalState(PluginApiSchema.CallerKey)] PluginCaller? caller, [Service] IPluginApiHost host)
    {
        PluginApiSchema.Caller(caller);
        return host.GetWidgetsAsync();
    }
}

/// <summary>Writes: each acts on the calling widget only.</summary>
[GraphQLName("Mutation")]
public sealed class PluginMutation
{
    [GraphQLDescription("Merge-Menu: sets the calling widget's own right-click items. With `includeDefault: true` they come first, then a separator and GlassLedge's menu; with false only the plugin's items show. Choosing one sends a MENU_ITEM_CLICKED event. Returns the merged menu. Send an empty list to go back to GlassLedge's menu alone.")]
    public Task<IReadOnlyList<MenuItemInfo>> MergeMenu(
        [GlobalState(PluginApiSchema.CallerKey)] PluginCaller? caller,
        [Service] IPluginApiHost host,
        IReadOnlyList<MenuItemInput> items,
        bool includeDefault) =>
        host.MergeMenuAsync(PluginApiSchema.Caller(caller).WidgetId, items, includeDefault);

    [GraphQLDescription("Runs one of GlassLedge's default menu items (an id from `menu`) on the calling widget, as if the person chose it. False for an unknown or greyed-out id.")]
    public Task<bool> InvokeMenuItem(
        [GlobalState(PluginApiSchema.CallerKey)] PluginCaller? caller,
        [Service] IPluginApiHost host,
        string id) =>
        host.InvokeMenuItemAsync(PluginApiSchema.Caller(caller).WidgetId, id);

    [GraphQLDescription("Hands GlassLedge the widget's window handle. GlassLedge then keeps it on the desktop layer, out of the taskbar and Alt+Tab, and in order with the other widgets. The window must belong to the calling program.")]
    public Task<WidgetInfo> RegisterWindow(
        [GlobalState(PluginApiSchema.CallerKey)] PluginCaller? caller,
        [Service] IPluginApiHost host,
        long hwnd) =>
        host.RegisterWindowAsync(PluginApiSchema.Caller(caller).WidgetId, hwnd);

    [GraphQLDescription("Reports that the person dragged the widget to (x, y). GlassLedge keeps it on screen, saves it and returns where it really is; move the window there.")]
    public Task<PositionInfo> ReportMove(
        [GlobalState(PluginApiSchema.CallerKey)] PluginCaller? caller,
        [Service] IPluginApiHost host,
        double x,
        double y) =>
        host.ReportMoveAsync(PluginApiSchema.Caller(caller).WidgetId, x, y);

    [GraphQLDescription("Shows the calling widget's right-click menu at the mouse pointer. Call AllowSetForegroundWindow(ASFW_ANY) first so the menu can take focus.")]
    public Task<bool> OpenMenu([GlobalState(PluginApiSchema.CallerKey)] PluginCaller? caller, [Service] IPluginApiHost host) =>
        host.OpenMenuAsync(PluginApiSchema.Caller(caller).WidgetId);

    [GraphQLDescription("Opens a web address (http or https only) in the person's default browser.")]
    public bool OpenUri([GlobalState(PluginApiSchema.CallerKey)] PluginCaller? caller, [Service] IPluginApiHost host, string uri)
    {
        PluginApiSchema.Caller(caller);
        return host.OpenUri(uri);
    }

    [GraphQLDescription("Puts every widget back in its saved front-to-back order. Call after showing the window or after it stops taking keyboard focus.")]
    public Task<bool> Restack([GlobalState(PluginApiSchema.CallerKey)] PluginCaller? caller, [Service] IPluginApiHost host)
    {
        PluginApiSchema.Caller(caller);
        return host.RestackAsync();
    }
}

/// <summary>Events: what GlassLedge tells the widget's program as it happens.</summary>
[GraphQLName("Subscription")]
public sealed class PluginSubscription
{
    public ValueTask<ISourceStream<WidgetEvent>> SubscribeToWidgetEvents(
        [GlobalState(PluginApiSchema.CallerKey)] PluginCaller? caller,
        [Service] ITopicEventReceiver receiver,
        CancellationToken cancellationToken) =>
        receiver.SubscribeAsync<WidgetEvent>(PluginApiSchema.Topic(PluginApiSchema.Caller(caller).WidgetId), cancellationToken);

    [Subscribe(With = nameof(SubscribeToWidgetEvents))]
    [GraphQLDescription("Everything that happens to the calling widget: theme, size, position and visibility changes, clicks on the plugin's own menu items, focus requests, and CLOSING. A plugin program should exit when this ends.")]
    public WidgetEvent WidgetEvents([EventMessage] WidgetEvent widgetEvent) => widgetEvent;
}
