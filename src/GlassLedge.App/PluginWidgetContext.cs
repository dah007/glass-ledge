using System.ComponentModel;
using System.Diagnostics;
using CoreWidgetSize = GlassLedge.Core.Models.WidgetSize;
using GlassLedge.PluginApi;

namespace GlassLedge.App;

/// <summary>
/// GlassLedge's side of <see cref="IWidgetContext"/>: what one plugin widget is allowed to ask of the app.
/// <para>
/// <see cref="HostSize"/> is resolved here, in the constructor, rather than later by
/// <see cref="PluginWidgetWindow"/> — <c>PluginManager.Create</c> calls <c>IWidgetPlugin.CreateBody</c>
/// before any <see cref="PluginWidgetWindow"/> exists, so this is the one point guaranteed to run first.
/// </para>
/// <para>
/// <see cref="HostSize"/> (GlassLedge's own <c>WidgetSize</c>, shared with folder widgets) and the public
/// <see cref="Size"/> (the plugin contract's own <c>WidgetSize</c>, in <c>GlassLedge.PluginApi</c>) are
/// deliberately different types, converted only here — see <see cref="ToApiSize"/> and
/// <see cref="GlassLedge.PluginApi.WidgetSize"/>'s doc comment for why.
/// </para>
/// </summary>
internal sealed class PluginWidgetContext : IWidgetContext
{
    internal PluginWidgetContext(string pluginId, Guid widgetId,
        GlassLedge.Core.Models.PluginManifest? manifest = null, GlassLedge.Core.Models.PluginWidgetSettings? settings = null)
    {
        PluginId = pluginId;
        WidgetId = widgetId;
        HostSize = manifest?.Sizes is not null ? settings?.Size ?? CoreWidgetSize.Medium : null;
        PreviousPluginId = settings?.RenamedFrom;
    }

    public string? PreviousPluginId { get; }

    public string PluginId { get; }

    public Guid WidgetId { get; }

    /// <summary>
    /// The widget's size tier in GlassLedge's own type, for host code (<see cref="PluginWidgetWindow"/>) to
    /// read. Plugins see <see cref="Size"/> instead, the plugin contract's own equivalent type.
    /// </summary>
    internal CoreWidgetSize? HostSize { get; private set; }

    public WidgetSize? Size => HostSize is { } size ? ToApiSize(size) : null;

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
    internal void UpdateSize(CoreWidgetSize? size)
    {
        HostSize = size;
        try
        {
            SizeChanged?.Invoke(this, EventArgs.Empty);
        }
        catch (Exception)
        {
            // Same discipline as RaiseClosed: plugin code ran in a handler; its mistake doesn't break the host.
        }
    }

    /// <summary>
    /// Converts GlassLedge's own size tier to the plugin contract's equivalent. The two enums are always
    /// kept in the same order with the same names, so this is just a direct, exhaustive mapping.
    /// </summary>
    internal static WidgetSize ToApiSize(CoreWidgetSize size) => size switch
    {
        CoreWidgetSize.Small => WidgetSize.Small,
        CoreWidgetSize.Medium => WidgetSize.Medium,
        CoreWidgetSize.Large => WidgetSize.Large,
        CoreWidgetSize.ExtraLarge => WidgetSize.ExtraLarge,
        _ => throw new ArgumentOutOfRangeException(nameof(size), size, "Unknown widget size."),
    };
}
