using System.Text.Json;
using System.Windows.Threading;

namespace GlassLedge.PluginSdk;

/// <summary>
/// The SDK's <see cref="IWidgetSession"/>: wraps <see cref="GlassLedgeClient"/>, keeps the widget's latest
/// state (theme, size, position, visibility), and turns GlassLedge's <c>widgetEvents</c> into .NET events on
/// the UI thread. <see cref="GlassWidgetWindow"/> listens to the internal events; plugin code uses the public ones.
/// </summary>
internal sealed class WidgetSession : IWidgetSession, IDisposable
{
    private readonly Dispatcher _dispatcher;
    private readonly CancellationTokenSource _stop = new();

    private WidgetSession(GlassLedgeClient client, WidgetInfo info, Dispatcher dispatcher)
    {
        Client = client;
        _dispatcher = dispatcher;
        Info = info;
    }

    public string PluginId => Info.PluginId;

    public Guid WidgetId => Info.Id;

    public WidgetSize? Size => Info.Sizes.Current;

    public GlassLedgeClient Client { get; }

    /// <summary>The widget as GlassLedge last described it.</summary>
    internal WidgetInfo Info { get; private set; }

    public event EventHandler? Closed;

    public event EventHandler? SizeChanged;

    public event EventHandler<MenuItemClickedEventArgs>? MenuItemClicked;

    internal event EventHandler? ThemeChanged;

    internal event EventHandler? PositionChanged;

    internal event EventHandler? VisibilityChanged;

    internal event EventHandler? FocusRequested;

    /// <summary>Raised when the event connection to GlassLedge ends without a Closing event: GlassLedge has gone.</summary>
    internal event EventHandler? Disconnected;

    /// <summary>Reads the widget's starting state from GlassLedge (the API's <c>me</c>).</summary>
    internal static async Task<WidgetSession> ConnectAsync(GlassLedgeClient client, Dispatcher dispatcher)
    {
        var info = await client.ExecuteAsync<WidgetInfo>($"query {{ me {Selections.Widget} }}", "me").ConfigureAwait(true);
        return new WidgetSession(client, info, dispatcher);
    }

    /// <summary>Starts listening for <c>widgetEvents</c> in the background.</summary>
    internal void StartListening() => _ = ListenAsync();

    public async Task<bool> OpenUriAsync(Uri uri)
    {
        ArgumentNullException.ThrowIfNull(uri);
        return await Client.ExecuteAsync<bool>(
            "mutation ($uri: String!) { openUri(uri: $uri) }", "openUri", new { uri = uri.AbsoluteUri }).ConfigureAwait(true);
    }

    public Task<IReadOnlyList<MenuItem>> MergeMenuAsync(IReadOnlyList<MenuItemInput> items, bool includeDefault)
    {
        ArgumentNullException.ThrowIfNull(items);
        return Client.ExecuteAsync<IReadOnlyList<MenuItem>>(
            $"mutation ($items: [MenuItemInput!]!, $includeDefault: Boolean!) {{ mergeMenu(items: $items, includeDefault: $includeDefault) {Selections.MenuItem} }}",
            "mergeMenu",
            new { items, includeDefault });
    }

    /// <summary>Hands GlassLedge the window, so it can keep it on the desktop layer, out of Alt+Tab and in order.</summary>
    internal async Task RegisterWindowAsync(IntPtr hwnd)
    {
        Info = await Client.ExecuteAsync<WidgetInfo>(
            $"mutation ($hwnd: Long!) {{ registerWindow(hwnd: $hwnd) {Selections.Widget} }}",
            "registerWindow",
            new { hwnd = hwnd.ToInt64() }).ConfigureAwait(true);
    }

    /// <summary>Tells GlassLedge where the person dragged the widget. Returns where GlassLedge actually put it.</summary>
    internal async Task<WidgetPosition> ReportMoveAsync(double x, double y)
    {
        var position = await Client.ExecuteAsync<WidgetPosition>(
            $"mutation ($x: Float!, $y: Float!) {{ reportMove(x: $x, y: $y) {Selections.Position} }}",
            "reportMove",
            new { x, y }).ConfigureAwait(true);
        Info = Info with { Position = position };
        return position;
    }

    /// <summary>Asks GlassLedge to show the widget's right-click menu at the mouse pointer.</summary>
    internal Task OpenMenuAsync() => Client.ExecuteAsync("mutation { openMenu }");

    /// <summary>Asks GlassLedge to put every widget back in its saved front-to-back order.</summary>
    internal Task RestackAsync() => Client.ExecuteAsync("mutation { restack }");

    public void Dispose()
    {
        _stop.Cancel();
        _stop.Dispose();
        Client.Dispose();
    }

    private async Task ListenAsync()
    {
        var closing = false;
        try
        {
            await foreach (var data in Client.SubscribeAsync($"subscription {{ widgetEvents {Selections.Event} }}", null, _stop.Token).ConfigureAwait(false))
            {
                var widgetEvent = data.GetProperty("widgetEvents").Deserialize<WidgetEvent>(ApiJson.Options);
                if (widgetEvent is null)
                {
                    continue;
                }

                closing |= widgetEvent.Kind == WidgetEventKind.Closing;
                await _dispatcher.InvokeAsync(() => Apply(widgetEvent));
            }
        }
        catch (OperationCanceledException)
        {
            return;
        }
        catch (Exception)
        {
            // Can't reach GlassLedge any more; treated the same as the connection ending.
        }

        if (!closing && !_stop.IsCancellationRequested)
        {
            await _dispatcher.InvokeAsync(() => Disconnected?.Invoke(this, EventArgs.Empty));
        }
    }

    /// <summary>Records what changed and raises the matching event. Runs on the UI thread.</summary>
    internal void Apply(WidgetEvent widgetEvent)
    {
        switch (widgetEvent.Kind)
        {
            case WidgetEventKind.ThemeChanged when widgetEvent.Theme is { } theme:
                Info = Info with { Theme = theme };
                ThemeChanged?.Invoke(this, EventArgs.Empty);
                break;

            case WidgetEventKind.SizeChanged when widgetEvent.Sizes is { } sizes:
                Info = Info with { Sizes = sizes };
                SizeChanged?.Invoke(this, EventArgs.Empty);
                break;

            case WidgetEventKind.PositionChanged when widgetEvent.Position is { } position:
                Info = Info with { Position = position };
                PositionChanged?.Invoke(this, EventArgs.Empty);
                break;

            case WidgetEventKind.VisibilityChanged when widgetEvent.Visible is { } visible:
                Info = Info with { Visible = visible };
                VisibilityChanged?.Invoke(this, EventArgs.Empty);
                break;

            case WidgetEventKind.MenuItemClicked when widgetEvent.MenuItemId is { } id:
                MenuItemClicked?.Invoke(this, new MenuItemClickedEventArgs(id));
                break;

            case WidgetEventKind.FocusRequested:
                FocusRequested?.Invoke(this, EventArgs.Empty);
                break;

            case WidgetEventKind.Closing:
                Closed?.Invoke(this, EventArgs.Empty);
                break;
        }
    }
}
