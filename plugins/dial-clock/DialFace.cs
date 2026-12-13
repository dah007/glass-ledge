using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using GlassLedge.PluginApi;

namespace GlassLedge.Plugins.DialClock;

/// <summary>
/// The drawing, on a 160 x 160 canvas: a round face with 60 ticks (the 12 hour ticks longer and heavier),
/// hour and minute hands, a coral second hand with a short tail, and a centre cap. Used by the pane and by
/// the colour window's preview, so both always look the same.
/// </summary>
internal sealed class DialFace : Canvas
{
    internal const double DesignSize = 160;
    internal const double Center = DesignSize / 2;
    private const double FaceRadius = 72;
    private const double TickOuter = 66;
    private const double HourTickInner = 56;
    private const double MinuteTickInner = 61;
    private const double HourHand = 36;
    private const double MinuteHand = 54;
    private const double SecondHand = 58;
    private const double SecondTail = 12;

    private readonly Ellipse _face;
    private readonly List<Line> _hourTicks = [];
    private readonly List<Line> _minuteTicks = [];
    private readonly Line _hour;
    private readonly Line _minute;
    private readonly Line _second;
    private readonly Ellipse _cap;
    private readonly Ellipse _capDot;

    internal DialFace()
    {
        Width = DesignSize;
        Height = DesignSize;

        _face = new Ellipse { Width = FaceRadius * 2, Height = FaceRadius * 2, StrokeThickness = 1.5 };
        SetLeft(_face, Center - FaceRadius);
        SetTop(_face, Center - FaceRadius);
        Children.Add(_face);

        for (var i = 0; i < 60; i++)
        {
            var isHour = i % 5 == 0;
            var (x1, y1) = PointAt(i * 6, TickOuter);
            var (x2, y2) = PointAt(i * 6, isHour ? HourTickInner : MinuteTickInner);
            var tick = new Line { X1 = x1, Y1 = y1, X2 = x2, Y2 = y2, StrokeThickness = isHour ? 3 : 1.2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            (isHour ? _hourTicks : _minuteTicks).Add(tick);
            Children.Add(tick);
        }

        _hour = Hand(5.5);
        _minute = Hand(3.5);
        _second = Hand(1.6);
        _cap = Dot(5);
        _capDot = Dot(2);
    }

    /// <summary>The angle of each hand, in degrees clockwise from 12 o'clock. Hour and minute hands creep.</summary>
    internal static (double Hour, double Minute, double Second) Angles(DateTime time) =>
        ((time.Hour % 12 + time.Minute / 60.0) * 30,
         (time.Minute + time.Second / 60.0) * 6,
         time.Second * 6);

    internal void ShowTime(DateTime time)
    {
        var (hour, minute, second) = Angles(time);
        Aim(_hour, hour, HourHand, 0);
        Aim(_minute, minute, MinuteHand, 0);
        Aim(_second, second, SecondHand, SecondTail);
    }

    /// <summary>The person's colours, with a soft shadow so the face reads over any wallpaper.</summary>
    internal void Paint(DialColors colors)
    {
        _face.Fill = new SolidColorBrush(colors.Face);
        _face.Stroke = new SolidColorBrush(DialColors.Faint(colors.Ticks));
        Brush hour = new SolidColorBrush(colors.Ticks), minute = new SolidColorBrush(DialColors.Faint(colors.Ticks));
        _hourTicks.ForEach(t => t.Stroke = hour);
        _minuteTicks.ForEach(t => t.Stroke = minute);
        _hour.Stroke = _minute.Stroke = new SolidColorBrush(colors.Hands);
        _second.Stroke = new SolidColorBrush(colors.Seconds);
        _cap.Fill = new SolidColorBrush(colors.Hands);
        _capDot.Fill = new SolidColorBrush(colors.Seconds);
        Effect = new DropShadowEffect { Color = Colors.Black, Opacity = 0.45, BlurRadius = 8, ShadowDepth = 1 };
    }

    /// <summary>Windows High Contrast: GlassLedge draws its card, and everything follows its theme brushes.</summary>
    internal void PaintHighContrast()
    {
        _face.Fill = Brushes.Transparent;
        PluginTheme.Bind(_face, Shape.StrokeProperty, PluginTheme.Border);
        foreach (var tick in _hourTicks.Concat(_minuteTicks))
        {
            PluginTheme.Bind(tick, Shape.StrokeProperty, PluginTheme.Text);
        }

        PluginTheme.Bind(_hour, Shape.StrokeProperty, PluginTheme.Text);
        PluginTheme.Bind(_minute, Shape.StrokeProperty, PluginTheme.Text);
        PluginTheme.Bind(_second, Shape.StrokeProperty, PluginTheme.Accent);
        PluginTheme.Bind(_cap, Shape.FillProperty, PluginTheme.Text);
        PluginTheme.Bind(_capDot, Shape.FillProperty, PluginTheme.Accent);
        Effect = null;
    }

    private Line Hand(double width)
    {
        var line = new Line { StrokeThickness = width, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
        Children.Add(line);
        return line;
    }

    private Ellipse Dot(double radius)
    {
        var dot = new Ellipse { Width = radius * 2, Height = radius * 2 };
        SetLeft(dot, Center - radius);
        SetTop(dot, Center - radius);
        Children.Add(dot);
        return dot;
    }

    private static void Aim(Line hand, double degrees, double length, double tail)
    {
        (hand.X2, hand.Y2) = PointAt(degrees, length);
        (hand.X1, hand.Y1) = PointAt(degrees + 180, tail);
    }

    private static (double X, double Y) PointAt(double degrees, double radius)
    {
        var radians = (degrees - 90) * Math.PI / 180;
        return (Center + radius * Math.Cos(radians), Center + radius * Math.Sin(radians));
    }
}
