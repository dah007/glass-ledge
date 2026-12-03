using System.Windows;
using GlassLedge.PluginApi;

namespace GlassLedge.Plugins.Clock;

/// <summary>The plugin's entry point. See <see cref="ClockView"/> for the widget's contents.</summary>
public sealed class ClockPlugin : IWidgetPlugin
{
    /// <inheritdoc />
    public FrameworkElement CreateBody(IWidgetContext context) => new ClockView(context);
}
