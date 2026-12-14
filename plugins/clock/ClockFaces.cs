using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using GlassLedge.PluginApi;
using Path = System.Windows.Shapes.Path;

namespace GlassLedge.Plugins.Clock;

/// <summary>One way of drawing the time, on a 160 x 160 canvas.</summary>
internal interface IClockFace
{
    ClockFaceKind Kind { get; }

    FrameworkElement Element { get; }

    /// <summary>True when the face shows the date itself (Digital), so no date line goes under it.</summary>
    bool ShowsOwnDate { get; }

    void Show(DateTime time, ClockSettings settings);

    void Paint(ClockColors colors);

    /// <summary>Windows High Contrast: GlassLedge draws its card, and the face follows its theme brushes.</summary>
    void PaintHighContrast();
}

/// <summary>Shared geometry for the faces.</summary>
internal static class FaceGeometry
{
    internal const double Size = 160;
    internal const double Center = Size / 2;

    /// <summary>The point at <paramref name="degrees"/> clockwise from 12 o'clock, <paramref name="radius"/> from the centre.</summary>
    internal static Point At(double degrees, double radius)
    {
        var radians = (degrees - 90) * Math.PI / 180;
        return new Point(Center + radius * Math.Cos(radians), Center + radius * Math.Sin(radians));
    }

    internal static void Place(UIElement element, double left, double top)
    {
        Canvas.SetLeft(element, left);
        Canvas.SetTop(element, top);
    }

    internal static Ellipse Circle(Canvas canvas, double radius)
    {
        var circle = new Ellipse { Width = radius * 2, Height = radius * 2 };
        Place(circle, Center - radius, Center - radius);
        canvas.Children.Add(circle);
        return circle;
    }

    internal static TextBlock Text(Canvas canvas, double top, double size, FontWeight weight)
    {
        var text = new TextBlock { Width = Size, TextAlignment = TextAlignment.Center, FontSize = size, FontWeight = weight };
        Place(text, 0, top);
        canvas.Children.Add(text);
        return text;
    }

    /// <summary>The share of each orbit filled: seconds of the minute, minutes of the hour, hours of 12.</summary>
    internal static (double Seconds, double Minutes, double Hours) Fractions(DateTime time) =>
        (time.Second / 60.0, (time.Minute + time.Second / 60.0) / 60.0, (time.Hour % 12 + time.Minute / 60.0) / 12.0);

    /// <summary>Each hand's angle in degrees from 12 o'clock. Hour and minute hands creep.</summary>
    internal static (double Hour, double Minute, double Second) Angles(DateTime time) =>
        ((time.Hour % 12 + time.Minute / 60.0) * 30, (time.Minute + time.Second / 60.0) * 6, time.Second * 6);

    /// <summary>How far through the day <paramref name="time"/> is, 0 at midnight to just under 1.</summary>
    internal static double DayFraction(DateTime time) => time.TimeOfDay.TotalMinutes / (24 * 60);
}

/// <summary>The time as text, with the seconds in the accent colour, AM/PM and the date underneath.</summary>
internal sealed class DigitalFace : Canvas, IClockFace
{
    private readonly TextBlock _time;
    private readonly Run _hourMinute = new();
    private readonly Run _seconds = new();
    private readonly Run _amPm = new();
    private readonly TextBlock _date;

    internal DigitalFace()
    {
        Width = FaceGeometry.Size;
        Height = FaceGeometry.Size;
        _time = FaceGeometry.Text(this, 46, 46, FontWeights.SemiBold);
        _seconds.FontSize = 22;
        _amPm.FontSize = 16;
        _time.Inlines.Add(_hourMinute);
        _time.Inlines.Add(_seconds);
        _time.Inlines.Add(_amPm);
        _date = FaceGeometry.Text(this, 106, 16, FontWeights.Normal);
    }

    public ClockFaceKind Kind => ClockFaceKind.Digital;

    public FrameworkElement Element => this;

    public bool ShowsOwnDate => true;

    public void Show(DateTime time, ClockSettings settings)
    {
        _hourMinute.Text = settings.HourMinute(time);
        _seconds.Text = settings.ShowSeconds ? time.ToString(":ss") : "";
        var amPm = settings.AmPm(time);
        _amPm.Text = amPm.Length > 0 ? " " + amPm : "";

        // Long times (24-hour with seconds, or 12-hour with AM/PM and seconds) shrink to stay inside the square.
        _time.FontSize = settings.ShowSeconds && amPm.Length > 0 ? 36 : 46;
        _date.Text = settings.ShowDate ? ClockSettings.ShortDate(time) : "";
    }

    public void Paint(ClockColors colors)
    {
        _time.Foreground = new SolidColorBrush(colors.Text);
        _seconds.Foreground = new SolidColorBrush(colors.Accent);
        _amPm.Foreground = _date.Foreground = new SolidColorBrush(ClockColors.Faded(colors.Text, 0.75));
    }

    public void PaintHighContrast()
    {
        PluginTheme.Bind(_time, TextBlock.ForegroundProperty, PluginTheme.Text);
        PluginTheme.Bind(_date, TextBlock.ForegroundProperty, PluginTheme.SecondaryText);
        _seconds.ClearValue(TextElement.ForegroundProperty);
        _amPm.ClearValue(TextElement.ForegroundProperty);
    }
}

/// <summary>Seconds, minutes and hours as three rings around a centre disc showing the time.</summary>
internal sealed class OrbitFace : Canvas, IClockFace
{
    private readonly Ellipse _background;
    private readonly Ring _seconds;
    private readonly Ring _minutes;
    private readonly Ring _hours;
    private readonly Ellipse _core;
    private readonly TextBlock _time;

    internal OrbitFace()
    {
        Width = FaceGeometry.Size;
        Height = FaceGeometry.Size;
        _background = FaceGeometry.Circle(this, 78);
        _seconds = new Ring(this, 70);
        _minutes = new Ring(this, 55);
        _hours = new Ring(this, 40);
        _core = FaceGeometry.Circle(this, 25);
        _time = FaceGeometry.Text(this, FaceGeometry.Center - 9, 13, FontWeights.SemiBold);
    }

    public ClockFaceKind Kind => ClockFaceKind.Orbit;

    public FrameworkElement Element => this;

    public bool ShowsOwnDate => false;

    public void Show(DateTime time, ClockSettings settings)
    {
        var (seconds, minutes, hours) = FaceGeometry.Fractions(time);
        _seconds.Show(seconds);
        _seconds.Visible = settings.ShowSeconds;
        _minutes.Show(minutes);
        _hours.Show(hours);
        _time.Text = settings.HourMinute(time);
    }

    public void Paint(ClockColors colors)
    {
        _background.Fill = new SolidColorBrush(colors.Background);
        _hours.Paint(colors.Primary);
        _minutes.Paint(colors.Primary);
        _seconds.Paint(colors.Accent);
        _core.Fill = new SolidColorBrush(colors.Accent);
        _time.Foreground = new SolidColorBrush(ClockColors.TextOn(colors.Accent));
    }

    public void PaintHighContrast()
    {
        _background.Fill = Brushes.Transparent;
        _hours.Bind(PluginTheme.Text);
        _minutes.Bind(PluginTheme.Text);
        _seconds.Bind(PluginTheme.Accent);
        PluginTheme.Bind(_core, Shape.FillProperty, PluginTheme.Accent);
        PluginTheme.Bind(_time, TextBlock.ForegroundProperty, PluginTheme.Text);
    }

    /// <summary>One orbit: a faint track, an arc from 12 o'clock, and a dot riding the end of the arc.</summary>
    private sealed class Ring
    {
        private readonly double _radius;
        private readonly Ellipse _track;
        private readonly Path _arc;
        private readonly Ellipse _dot;

        internal Ring(Canvas canvas, double radius)
        {
            _radius = radius;
            _track = FaceGeometry.Circle(canvas, radius);
            _track.StrokeThickness = 2;
            _arc = new Path { StrokeThickness = 5, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            canvas.Children.Add(_arc);
            _dot = new Ellipse { Width = 12, Height = 12 };
            canvas.Children.Add(_dot);
        }

        internal bool Visible
        {
            set
            {
                var visibility = value ? Visibility.Visible : Visibility.Collapsed;
                _track.Visibility = _arc.Visibility = _dot.Visibility = visibility;
            }
        }

        internal void Paint(Color color)
        {
            _track.Stroke = new SolidColorBrush(ClockColors.Faded(color, 0.25));
            _arc.Stroke = new SolidColorBrush(color);
            _dot.Fill = new SolidColorBrush(color);
        }

        internal void Bind(string key)
        {
            PluginTheme.Bind(_track, Shape.StrokeProperty, PluginTheme.Border);
            PluginTheme.Bind(_arc, Shape.StrokeProperty, key);
            PluginTheme.Bind(_dot, Shape.FillProperty, key);
        }

        /// <summary>Fills <paramref name="fraction"/> (0 to 1) of the ring clockwise from 12 o'clock.</summary>
        internal void Show(double fraction)
        {
            var angle = Math.Clamp(fraction, 0, 1) * 360;
            var end = FaceGeometry.At(angle, _radius);
            FaceGeometry.Place(_dot, end.X - 6, end.Y - 6);
            if (angle < 0.5)
            {
                _arc.Data = null; // at the top of the minute or hour only the dot shows
                return;
            }

            var sweep = Math.Min(angle, 359.9); // an arc can't end where it starts
            var figure = new PathFigure { StartPoint = FaceGeometry.At(0, _radius) };
            figure.Segments.Add(new ArcSegment(FaceGeometry.At(sweep, _radius), new Size(_radius, _radius), 0, sweep > 180, SweepDirection.Clockwise, true));
            var geometry = new PathGeometry();
            geometry.Figures.Add(figure);
            geometry.Freeze();
            _arc.Data = geometry;
        }
    }
}

/// <summary>An analog face: 60 ticks, hour and minute hands, a second hand with a short tail, and a cap.</summary>
internal sealed class DialFace : Canvas, IClockFace
{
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
        Width = FaceGeometry.Size;
        Height = FaceGeometry.Size;
        _face = FaceGeometry.Circle(this, 72);
        _face.StrokeThickness = 1.5;
        for (var i = 0; i < 60; i++)
        {
            var isHour = i % 5 == 0;
            var outer = FaceGeometry.At(i * 6, 66);
            var inner = FaceGeometry.At(i * 6, isHour ? 56 : 61);
            var tick = new Line { X1 = outer.X, Y1 = outer.Y, X2 = inner.X, Y2 = inner.Y, StrokeThickness = isHour ? 3 : 1.2, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
            (isHour ? _hourTicks : _minuteTicks).Add(tick);
            Children.Add(tick);
        }

        _hour = Hand(5.5);
        _minute = Hand(3.5);
        _second = Hand(1.6);
        _cap = FaceGeometry.Circle(this, 5);
        _capDot = FaceGeometry.Circle(this, 2);
    }

    public ClockFaceKind Kind => ClockFaceKind.Dial;

    public FrameworkElement Element => this;

    public bool ShowsOwnDate => false;

    public void Show(DateTime time, ClockSettings settings)
    {
        var (hour, minute, second) = FaceGeometry.Angles(time);
        Aim(_hour, hour, 36, 0);
        Aim(_minute, minute, 54, 0);
        Aim(_second, second, 58, 12);
        _second.Visibility = _capDot.Visibility = settings.ShowSeconds ? Visibility.Visible : Visibility.Collapsed;
    }

    public void Paint(ClockColors colors)
    {
        _face.Fill = new SolidColorBrush(colors.Background);
        _face.Stroke = new SolidColorBrush(ClockColors.Faded(colors.Primary, 0.45));
        Brush strong = new SolidColorBrush(colors.Primary), faint = new SolidColorBrush(ClockColors.Faded(colors.Primary, 0.45));
        _hourTicks.ForEach(t => t.Stroke = strong);
        _minuteTicks.ForEach(t => t.Stroke = faint);
        _hour.Stroke = _minute.Stroke = strong;
        _cap.Fill = strong;
        _second.Stroke = new SolidColorBrush(colors.Accent);
        _capDot.Fill = new SolidColorBrush(colors.Accent);
    }

    public void PaintHighContrast()
    {
        _face.Fill = Brushes.Transparent;
        PluginTheme.Bind(_face, Shape.StrokeProperty, PluginTheme.Border);
        foreach (var shape in _hourTicks.Concat(_minuteTicks).Append(_hour).Append(_minute))
        {
            PluginTheme.Bind(shape, Shape.StrokeProperty, PluginTheme.Text);
        }

        PluginTheme.Bind(_second, Shape.StrokeProperty, PluginTheme.Accent);
        PluginTheme.Bind(_cap, Shape.FillProperty, PluginTheme.Text);
        PluginTheme.Bind(_capDot, Shape.FillProperty, PluginTheme.Accent);
    }

    private Line Hand(double width)
    {
        var line = new Line { StrokeThickness = width, StrokeStartLineCap = PenLineCap.Round, StrokeEndLineCap = PenLineCap.Round };
        Children.Add(line);
        return line;
    }

    private static void Aim(Line hand, double degrees, double length, double tail)
    {
        var tip = FaceGeometry.At(degrees, length);
        var back = FaceGeometry.At(degrees + 180, tail);
        (hand.X1, hand.Y1, hand.X2, hand.Y2) = (back.X, back.Y, tip.X, tip.Y);
    }
}

/// <summary>
/// A round glass that fills with the day, midnight to midnight, under a softly waved surface. The time is
/// drawn twice, in the glass's text colour and clipped to the liquid in the liquid's, so it reads wherever
/// the level crosses it. The level glides to each new minute.
/// </summary>
internal sealed class FillFace : Canvas, IClockFace
{
    private const double Radius = 64;
    private const double Top = FaceGeometry.Center - Radius;
    private const double Bottom = FaceGeometry.Center + Radius;

    private readonly Ellipse _glass;
    private readonly Ellipse _rim;
    private readonly Path _front;
    private readonly Path _back;
    private readonly TranslateTransform _level = new(0, Bottom);
    private readonly (TextBlock Time, TextBlock Label) _onGlass;
    private readonly (TextBlock Time, TextBlock Label) _onLiquid;
    private double _shown = double.NaN;

    internal FillFace()
    {
        Width = FaceGeometry.Size;
        Height = FaceGeometry.Size;
        _glass = FaceGeometry.Circle(this, Radius);

        var liquid = new Canvas { Width = FaceGeometry.Size, Height = FaceGeometry.Size, Clip = new EllipseGeometry(new Point(FaceGeometry.Center, FaceGeometry.Center), Radius, Radius) };
        _back = new Path { Data = Wave(), Opacity = 0.35, RenderTransform = new TransformGroup { Children = { new TranslateTransform(-10, 4), _level } } };
        _front = new Path { Data = Wave(), RenderTransform = _level };
        liquid.Children.Add(_back);
        liquid.Children.Add(_front);
        Children.Add(liquid);

        _rim = FaceGeometry.Circle(this, Radius + 3);
        _rim.StrokeThickness = 3;

        _onGlass = Labels(this);
        var onLiquid = new Canvas { Width = FaceGeometry.Size, Height = FaceGeometry.Size };
        var clip = Wave().Clone();
        clip.Transform = _level;
        onLiquid.Clip = clip;
        _onLiquid = Labels(onLiquid);
        Children.Add(onLiquid);
    }

    public ClockFaceKind Kind => ClockFaceKind.Fill;

    public FrameworkElement Element => this;

    public bool ShowsOwnDate => false;

    /// <summary>The level's top edge for a fill of 0 to 1: the glass's bottom at 0, its top at 1.</summary>
    internal static double LevelFor(double fraction) => Bottom - (Bottom - Top) * Math.Clamp(fraction, 0, 1);

    public void Show(DateTime time, ClockSettings settings)
    {
        var text = settings.HourMinute(time) + (settings.ShowSeconds ? time.ToString(":ss") : "");
        var label = settings.AmPm(time);
        _onGlass.Time.Text = _onLiquid.Time.Text = text;
        _onGlass.Label.Text = _onLiquid.Label.Text = label;
        _onGlass.Time.FontSize = _onLiquid.Time.FontSize = settings.ShowSeconds ? 22 : 26;

        var target = LevelFor(FaceGeometry.DayFraction(time));
        if (Math.Abs(target - _shown) < 0.01)
        {
            return;
        }

        var first = double.IsNaN(_shown);
        _shown = target;
        if (first)
        {
            _level.Y = target;
        }
        else
        {
            _level.BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(target, TimeSpan.FromMilliseconds(600)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        }
    }

    public void Paint(ClockColors colors)
    {
        _glass.Fill = new SolidColorBrush(colors.Background);
        _rim.Stroke = new SolidColorBrush(ClockColors.Faded(colors.Text, 0.25));
        _front.Fill = _back.Fill = new SolidColorBrush(colors.Primary);
        Brush onGlass = new SolidColorBrush(colors.Background.A < 0x80 ? colors.Text : ClockColors.TextOn(colors.Background));
        Brush onLiquid = new SolidColorBrush(ClockColors.TextOn(colors.Primary));
        _onGlass.Time.Foreground = _onGlass.Label.Foreground = onGlass;
        _onLiquid.Time.Foreground = _onLiquid.Label.Foreground = onLiquid;
    }

    public void PaintHighContrast()
    {
        _glass.Fill = Brushes.Transparent;
        PluginTheme.Bind(_rim, Shape.StrokeProperty, PluginTheme.Border);
        PluginTheme.Bind(_front, Shape.FillProperty, PluginTheme.Accent);
        PluginTheme.Bind(_back, Shape.FillProperty, PluginTheme.Accent);
        PluginTheme.Bind(_onGlass.Time, TextBlock.ForegroundProperty, PluginTheme.Text);
        PluginTheme.Bind(_onGlass.Label, TextBlock.ForegroundProperty, PluginTheme.Text);
        _onLiquid.Time.Foreground = _onLiquid.Label.Foreground = SystemColors.HighlightTextBrush;
    }

    /// <summary>The liquid with its surface at y = 0: a gentle wave, wider than the glass, filled 160 units down.</summary>
    private static Geometry Wave()
    {
        var geometry = Geometry.Parse("M -30,0 Q -8,-7 14,0 T 58,0 T 102,0 T 146,0 T 190,0 V 160 H -30 Z");
        geometry.Freeze();
        return geometry;
    }

    private static (TextBlock Time, TextBlock Label) Labels(Canvas canvas) =>
        (FaceGeometry.Text(canvas, FaceGeometry.Center - 22, 26, FontWeights.Bold), FaceGeometry.Text(canvas, FaceGeometry.Center + 10, 11, FontWeights.SemiBold));
}
