using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using GlassLedge.PluginApi;
using Path = System.Windows.Shapes.Path;

namespace GlassLedge.Plugins.OrbitClock;

/// <summary>
/// The drawing itself, on a 160 x 160 canvas: three orbits around a centre disc with the time on it. Seconds
/// on the outer ring, minutes in the middle, hours (12-hour) inside. Each ring is a faint track, an arc from
/// 12 o'clock to the value, and a dot riding the end of the arc. Used by the pane and by the colour window's
/// preview, so both always look the same.
/// </summary>
internal sealed class OrbitFace : Canvas
{
    internal const double DesignSize = 160;
    internal const double Center = DesignSize / 2;
    internal const double SecondsRadius = 70;
    internal const double MinutesRadius = 55;
    internal const double HoursRadius = 40;
    private const double ArcWidth = 5;
    private const double TrackWidth = 2;
    private const double DotRadius = 6;
    private const double CoreRadius = 25;

    private readonly Ring _seconds;
    private readonly Ring _minutes;
    private readonly Ring _hours;
    private readonly Ellipse _core;

    internal OrbitFace()
    {
        Width = DesignSize;
        Height = DesignSize;
        _seconds = new Ring(this, SecondsRadius);
        _minutes = new Ring(this, MinutesRadius);
        _hours = new Ring(this, HoursRadius);

        _core = new Ellipse { Width = CoreRadius * 2, Height = CoreRadius * 2 };
        SetLeft(_core, Center - CoreRadius);
        SetTop(_core, Center - CoreRadius);
        Children.Add(_core);

        TimeText = new TextBlock { Width = CoreRadius * 2, TextAlignment = TextAlignment.Center, FontSize = 13, FontWeight = FontWeights.SemiBold };
        SetLeft(TimeText, Center - CoreRadius);
        SetTop(TimeText, Center - 9);
        Children.Add(TimeText);
    }

    internal TextBlock TimeText { get; }

    /// <summary>The share of each ring that is filled for a time: seconds of the minute, minutes of the hour, hours of 12.</summary>
    internal static (double Seconds, double Minutes, double Hours) Fractions(DateTime time) =>
        (time.Second / 60.0,
         (time.Minute + time.Second / 60.0) / 60.0,
         (time.Hour % 12 + time.Minute / 60.0) / 12.0);

    internal void ShowTime(DateTime time)
    {
        var (seconds, minutes, hours) = Fractions(time);
        _seconds.Show(seconds);
        _minutes.Show(minutes);
        _hours.Show(hours);
        TimeText.Text = time.ToString("h:mm");
    }

    /// <summary>The person's colours, with a soft shadow so the rings read over any wallpaper.</summary>
    internal void Paint(OrbitColors colors)
    {
        _seconds.Paint(colors.Seconds);
        _minutes.Paint(colors.Minutes);
        _hours.Paint(colors.Hours);
        _core.Fill = new SolidColorBrush(colors.Center);
        TimeText.Foreground = new SolidColorBrush(OrbitColors.TextOn(colors.Center));
        Effect = new DropShadowEffect { Color = Colors.Black, Opacity = 0.45, BlurRadius = 8, ShadowDepth = 1 };
    }

    /// <summary>Windows High Contrast: GlassLedge draws its card, and everything follows its theme brushes.</summary>
    internal void PaintHighContrast()
    {
        _hours.Bind(PluginTheme.Text, PluginTheme.Border);
        _minutes.Bind(PluginTheme.Text, PluginTheme.Border);
        _seconds.Bind(PluginTheme.Accent, PluginTheme.Border);
        PluginTheme.Bind(_core, Shape.FillProperty, PluginTheme.Accent);
        PluginTheme.Bind(TimeText, TextBlock.ForegroundProperty, PluginTheme.Text);
        Effect = null;
    }

    /// <summary>One orbit: the faint full-circle track, the arc from 12 o'clock, and the dot at the arc's end.</summary>
    private sealed class Ring
    {
        private readonly double _radius;
        private readonly Ellipse _track;
        private readonly Path _arc;
        private readonly Ellipse _dot;

        internal Ring(Canvas canvas, double radius)
        {
            _radius = radius;
            _track = new Ellipse { Width = radius * 2, Height = radius * 2, StrokeThickness = TrackWidth };
            SetLeft(_track, Center - radius);
            SetTop(_track, Center - radius);
            _arc = new Path { StrokeThickness = ArcWidth, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            _dot = new Ellipse { Width = DotRadius * 2, Height = DotRadius * 2 };
            canvas.Children.Add(_track);
            canvas.Children.Add(_arc);
            canvas.Children.Add(_dot);
        }

        internal void Paint(Color color)
        {
            _track.Stroke = new SolidColorBrush(OrbitColors.TrackFor(color));
            _arc.Stroke = new SolidColorBrush(color);
            _dot.Fill = new SolidColorBrush(color);
        }

        internal void Bind(string arcKey, string trackKey)
        {
            PluginTheme.Bind(_track, Shape.StrokeProperty, trackKey);
            PluginTheme.Bind(_arc, Shape.StrokeProperty, arcKey);
            PluginTheme.Bind(_dot, Shape.FillProperty, arcKey);
        }

        /// <summary>Fills <paramref name="fraction"/> (0 to 1) of the ring clockwise from 12 o'clock.</summary>
        internal void Show(double fraction)
        {
            var angle = Math.Clamp(fraction, 0, 1) * 360;
            var end = PointAt(angle);
            SetLeft(_dot, end.X - DotRadius);
            SetTop(_dot, end.Y - DotRadius);

            if (angle < 0.5)
            {
                _arc.Data = null; // at the top of the minute or hour only the dot shows
                return;
            }

            // An arc can't start and end on the same point, so a full ring stops a hair short.
            var sweep = Math.Min(angle, 359.9);
            var figure = new PathFigure { StartPoint = PointAt(0) };
            figure.Segments.Add(new ArcSegment(PointAt(sweep), new Size(_radius, _radius), 0, sweep > 180, SweepDirection.Clockwise, true));
            var geometry = new PathGeometry();
            geometry.Figures.Add(figure);
            geometry.Freeze();
            _arc.Data = geometry;
        }

        private Point PointAt(double degrees)
        {
            var radians = (degrees - 90) * Math.PI / 180;
            return new Point(Center + _radius * Math.Cos(radians), Center + _radius * Math.Sin(radians));
        }
    }
}
