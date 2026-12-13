using System.Windows;
using GlassLedge.PluginApi;

namespace GlassLedge.Plugins.OrbitClock;

/// <summary>The plugin's entry point. See <see cref="OrbitClockView"/> for the pane's contents.</summary>
public sealed class OrbitClockPlugin : IWidgetPlugin
{
    /// <inheritdoc />
    public FrameworkElement CreateBody(IWidgetContext context) => new OrbitClockView(context);
}
