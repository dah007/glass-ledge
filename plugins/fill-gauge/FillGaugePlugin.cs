using System.Windows;
using GlassLedge.PluginApi;

namespace GlassLedge.Plugins.FillGauge;

/// <summary>The plugin's entry point. See <see cref="FillGaugeView"/> for the pane's contents.</summary>
public sealed class FillGaugePlugin : IWidgetPlugin
{
    /// <inheritdoc />
    public FrameworkElement CreateBody(IWidgetContext context) => new FillGaugeView(context);
}
