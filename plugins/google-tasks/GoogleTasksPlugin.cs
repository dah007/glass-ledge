using System.Net.Http;
using System.Windows;
using GlassLedge.PluginApi;

namespace GlassLedge.Plugins.GoogleTasks;

/// <summary>
/// The plugin's entry point. GlassLedge makes one instance, so the one <see cref="GoogleTasksBackend"/> (and the
/// one <see cref="HttpClient"/>) made here serve every Google Tasks widget: sign in once, and each widget shows
/// the list it was set to. See <see cref="TasksView"/> for a widget's contents.
/// </summary>
public sealed class GoogleTasksPlugin : IWidgetPlugin
{
    private readonly Lazy<(PluginStorage Storage, GoogleTasksBackend Backend)> _shared = new(() =>
    {
        var storage = PluginStorage.ForCurrentUser();
        var http = new HttpClient { Timeout = TimeSpan.FromSeconds(30) };
        return (storage, new GoogleTasksBackend(storage, http));
    });

    /// <inheritdoc />
    public FrameworkElement CreateBody(IWidgetContext context)
    {
        var (storage, backend) = _shared.Value;
        return new TasksView(context, backend, storage);
    }
}
