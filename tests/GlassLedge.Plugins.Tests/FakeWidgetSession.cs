using GlassLedge.PluginSdk;

namespace GlassLedge.Plugins.Tests;

/// <summary>A stand-in for GlassLedge's side of the API, so plugins can be tested without the app or a connection.</summary>
internal sealed class FakeWidgetSession : IWidgetSession
{
    public string PluginId { get; init; } = "test-plugin";

    public Guid WidgetId { get; } = Guid.NewGuid();

    public WidgetSize? Size { get; set; }

    public GlassLedgeClient? Client => null;

    /// <summary>What the plugin asked to open, in order.</summary>
    public List<Uri> Opened { get; } = [];

    /// <summary>Set to false to pretend the browser couldn't start.</summary>
    public bool OpenSucceeds { get; set; } = true;

    /// <summary>The last items passed to <see cref="MergeMenuAsync"/>, and whether the defaults were included.</summary>
    public (IReadOnlyList<MenuItemInput> Items, bool IncludeDefault)? LastMenu { get; private set; }

    public event EventHandler? Closed;

    public event EventHandler? SizeChanged;

    public event EventHandler<MenuItemClickedEventArgs>? MenuItemClicked;

    public Task<bool> OpenUriAsync(Uri uri)
    {
        Opened.Add(uri);
        return Task.FromResult(OpenSucceeds);
    }

    public Task<IReadOnlyList<MenuItem>> MergeMenuAsync(IReadOnlyList<MenuItemInput> items, bool includeDefault)
    {
        LastMenu = (items, includeDefault);
        return Task.FromResult<IReadOnlyList<MenuItem>>([]);
    }

    public void RaiseClosed() => Closed?.Invoke(this, EventArgs.Empty);

    public void RaiseSizeChanged() => SizeChanged?.Invoke(this, EventArgs.Empty);

    public void RaiseMenuItemClicked(string id) => MenuItemClicked?.Invoke(this, new MenuItemClickedEventArgs(id));
}
