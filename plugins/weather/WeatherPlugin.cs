using System.Windows;
using GlassLedge.PluginApi;

namespace GlassLedge.Plugins.Weather;

/// <summary>The plugin's entry point. See <see cref="WeatherView"/> for the pane's contents.</summary>
public sealed class WeatherPlugin : IWidgetPlugin
{
    /// <inheritdoc />
    public FrameworkElement CreateBody(IWidgetContext context) => new WeatherView(context);
}
