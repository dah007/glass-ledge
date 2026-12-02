using System.ComponentModel;
using System.Diagnostics;
using GlassLedge.Core.Models;
using GlassLedge.PluginApi;

namespace GlassLedge.App;

/// <summary>
/// GlassLedge's side of <see cref="IWidgetContext"/>: what one plugin widget is allowed to ask of the app.
/// <para>
/// <see cref="Size"/> is resolved here, in the constructor, rather than later by
/// <see cref="PluginWidgetWindow"/> — <c>PluginManager.Create</c> calls <c>IWidgetPlugin.CreateBody</c>
/// before any <see cref="PluginWidgetWindow"/> exists, so this is the one point guaranteed to run first.
/// </para>
/// </summary>
internal sealed class PluginWidgetContext : IWidgetContext
{
    internal PluginWidgetContext(string pluginId, Guid widgetId,
        PluginManifest? manifest = null, PluginWidgetSettings? settings = null)
    {
        PluginId = pluginId;
        WidgetId = widgetId;
        Size = manifest?.Sizes is not null ? settings?.Size ?? WidgetSize.Medium : null;
    }

    public string PluginId { get; }

    public Guid WidgetId { get; }

    public WidgetSize? Size { get; private set; }

    public event EventHandler? Closed;

    public event EventHandler? SizeChanged;

    public bool TryOpenUri(Uri uri)
    {
        // Web addresses only: a plugin can't use this to start a program or open a file.
        if (uri is null || !uri.IsAbsoluteUri || uri.Scheme is not ("http" or "https"))
        {
            return false;
        }

        try
        {
            Process.Start(new ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
            return true;
        }
        catch (Win32Exception)
        {
            return false;
        }
    }

    /// <summary>Tells the plugin its widget is gone. A plugin's handler must not be able to break shutdown.</summary>
    internal void RaiseClosed()
    {
        try
        {
            Closed?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception)
        {
            // Plugin code ran in a handler; whatever it threw, the widget is closing regardless.
        }
    }

    /// <summary>The person picked a new size from the right-click menu. Called only by PluginWidgetWindow.</summary>
    internal void UpdateSize(WidgetSize? size)
    {
        Size = size;
        try
        {
            SizeChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception)
        {
            // Same discipline as RaiseClosed: plugin code ran in a handler; its mistake doesn't break the host.
        }
    }
}
