using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;
using GlassLedge.PluginApi;
using Path = System.Windows.Shapes.Path;

namespace GlassLedge.Plugins.Weather;

/// <summary>
/// Draws a Lucide icon (see <see cref="LucideIcons"/>) at any size, each part in its palette colour: coral sun,
/// lilac moon, amber lightning, blue rain and snow. Clouds use the pane's own text colour and detail icons its
/// secondary text, so both follow GlassLedge's light, dark and High Contrast themes. The fixed colours are
/// mid-tones chosen to read on both light and dark glass.
/// </summary>
internal static class WeatherIcon
{
    private static readonly Brush Sun = Frozen(Color.FromRgb(0xF2, 0x63, 0x52));
    private static readonly Brush Moon = Frozen(Color.FromRgb(0x9B, 0x86, 0xEA));
    private static readonly Brush Bolt = Frozen(Color.FromRgb(0xF0, 0xA0, 0x10));
    private static readonly Brush Rain = Frozen(Color.FromRgb(0x3C, 0x9C, 0xF0));

    internal static FrameworkElement Create(string name, double size, double strokeWidth = 2)
    {
        var canvas = new Canvas { Width = 24, Height = 24 };
        foreach (var (role, data) in LucideIcons.All[name])
        {
            var path = new Path
            {
                Data = Geometry.Parse(data),
                StrokeThickness = role == IconRole.Snow ? 3 : strokeWidth,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
                StrokeLineJoin = PenLineJoin.Round,
            };
            switch (role)
            {
                case IconRole.Sun:
                    path.Stroke = Sun;
                    break;
                case IconRole.Moon:
                    path.Stroke = Moon;
                    break;
                case IconRole.Bolt:
                    path.Stroke = Bolt;
                    break;
                case IconRole.Rain:
                case IconRole.Snow:
                    path.Stroke = Rain;
                    break;
                case IconRole.Fog:
                    PluginTheme.Bind(path, Shape.StrokeProperty, PluginTheme.Text);
                    path.Opacity = 0.7;
                    break;
                case IconRole.Cloud:
                    PluginTheme.Bind(path, Shape.StrokeProperty, PluginTheme.Text);
                    break;
                default:
                    PluginTheme.Bind(path, Shape.StrokeProperty, PluginTheme.SecondaryText);
                    break;
            }

            canvas.Children.Add(path);
        }

        return new Viewbox { Width = size, Height = size, Child = canvas, Stretch = Stretch.Uniform };
    }

    private static Brush Frozen(Color color)
    {
        var brush = new SolidColorBrush(color);
        brush.Freeze();
        return brush;
    }
}
