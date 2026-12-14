using System.Windows;
using GlassLedge.PluginApi;

namespace GlassLedge.Plugins.DashGauge;

/// <summary>The plugin's entry point. See <see cref="DashGaugeView"/> for the pane's contents.</summary>
public sealed class DashGaugePlugin : IWidgetPlugin
{
    /// <inheritdoc />
    public FrameworkElement CreateBody(IWidgetContext context) => new DashGaugeView(context);
}
