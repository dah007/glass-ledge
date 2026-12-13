using System.Windows;
using GlassLedge.PluginApi;

namespace GlassLedge.Plugins.DialClock;

/// <summary>The plugin's entry point. See <see cref="DialClockView"/> for the pane's contents.</summary>
public sealed class DialClockPlugin : IWidgetPlugin
{
    /// <inheritdoc />
    public FrameworkElement CreateBody(IWidgetContext context) => new DialClockView(context);
}
