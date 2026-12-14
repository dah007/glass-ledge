using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using Path = System.Windows.Shapes.Path;

namespace GlassLedge.Plugins.DashGauge;

/// <summary>The brushes one look needs. Built frozen, so painting never allocates per tick.</summary>
internal sealed record DashPalette(
    Brush Face, Brush Bezel, Brush Cutout, Brush Tick, Brush Minor, Brush Numerals,
    Brush Main, Brush Hot, Brush RedLine, Brush Needle, Brush Hub)
{
    private static readonly Color Coral = Color.FromRgb(0xFF, 0x6F, 0x5E);

    /// <summary>Night faces with indigo bezels: the Orbit 3a dark look.</summary>
    internal static readonly DashPalette Dark = Make(
        face: Color.FromRgb(0x18, 0x1B, 0x4A), face2: Color.FromRgb(0x0F, 0x11, 0x35), bezel: Color.FromRgb(0x3A, 0x45, 0xA6),
        ink: Colors.White, tickAlpha: 0x8C, minorAlpha: 0x40, numerals: Color.FromRgb(0xB7, 0xBB, 0xD6),
        main: Color.FromRgb(0x94, 0x9F, 0xE3), hot: Coral);

    /// <summary>White faces with periwinkle bezels: the Orbit 3a light look.</summary>
    internal static readonly DashPalette Light = Make(
        face: Colors.White, face2: Color.FromRgb(0xE4, 0xE7, 0xF6), bezel: Color.FromRgb(0x94, 0x9F, 0xE3),
        ink: Color.FromRgb(0x13, 0x15, 0x3D), tickAlpha: 0x99, minorAlpha: 0x40, numerals: Color.FromRgb(0x5A, 0x5F, 0x74),
        main: Color.FromRgb(0x3A, 0x45, 0xA6), hot: Color.FromRgb(0xC1, 0x3A, 0x2B));

    /// <summary>Windows High Contrast: the theme's own colours, no gradients, no see-through.</summary>
    internal static DashPalette HighContrast() => new(
        SystemColors.WindowBrush, SystemColors.WindowTextBrush, SystemColors.WindowBrush, SystemColors.WindowTextBrush,
        SystemColors.GrayTextBrush, SystemColors.WindowTextBrush, SystemColors.WindowTextBrush, SystemColors.HighlightBrush,
        SystemColors.HighlightBrush, SystemColors.HighlightBrush, SystemColors.WindowBrush);

    internal static DashPalette For(DashFaceStyle style, bool highContrast) =>
        highContrast ? HighContrast() : style == DashFaceStyle.Light ? Light : Dark;

    private static DashPalette Make(Color face, Color face2, Color bezel, Color ink, byte tickAlpha, byte minorAlpha, Color numerals, Color main, Color hot)
    {
        var gradient = new RadialGradientBrush(face, face2) { Center = new Point(.5, .38), GradientOrigin = new Point(.5, .38), RadiusX = .7, RadiusY = .7 };
        return new DashPalette(
            Freeze(gradient), Solid(bezel), Solid(face2), Solid(Color.FromArgb(tickAlpha, ink.R, ink.G, ink.B)),
            Solid(Color.FromArgb(minorAlpha, ink.R, ink.G, ink.B)), Solid(numerals), Solid(main), Solid(hot),
            Solid(Color.FromArgb(0x8C, hot.R, hot.G, hot.B)), Solid(Coral), Solid(face2));
    }

    private static Brush Solid(Color c) => Freeze(new SolidColorBrush(c));

    private static Brush Freeze(Brush b)
    {
        b.Freeze();
        return b;
    }
}

/// <summary>One dial's reading: where the needle points (0 to 100), and the number, unit and label shown.</summary>
internal sealed record DialReading(double Percent, string Number, string Unit, string Label)
{
    internal bool IsHot => Percent >= DashSettings.HotAt;
}

/// <summary>
/// The Inset cluster on a 340 x 200 canvas, as on the design canvas's "Dashboard 2 · Inset" board: a big
/// needle dial (0–100, numerals every 20, a red-line from 75) with a small dial set into its lower-right edge,
/// the way a fuel gauge sits in a speedometer. A ring in the small dial's face colour cuts it out of the big
/// one, so it reads as a separate instrument on top. Needles are coral; a reading at 75 or more turns coral.
/// </summary>
internal sealed class DashFace : Canvas
{
    internal const double DesignWidth = 340;
    internal const double DesignHeight = 200;

    /// <summary>One dial's geometry. Angles are degrees clockwise from 12 o'clock.</summary>
    internal sealed record Dial(
        double X, double Y, double Radius, double BezelWidth, double Start, double Sweep, bool Numerals, int Major,
        double NeedleLength, double Tail, double NeedleWidth, double HubRadius, double ReadX, double ReadY, double ReadSize, double LabelGap)
    {
        internal double AngleFor(double percent) => Start + Sweep * Math.Clamp(percent, 0, 100) / 100;
    }

    internal static readonly Dial Big = new(140, 98, 88, 6, -135, 270, true, 10, 70, 8, 3, 6, 134, 142, 20, 14);
    internal static readonly Dial Small = new(256, 140, 50, 5, -120, 240, false, 25, 36, 6, 2.2, 4, 256, 162, 13, 10);

    private static readonly Duration Glide = new(TimeSpan.FromMilliseconds(450));

    private readonly RotateTransform _bigNeedle = new(0, Big.X, Big.Y);
    private readonly RotateTransform _smallNeedle = new(0, Small.X, Small.Y);
    private readonly TextBlock _bigValue = ValueText(Big);
    private readonly TextBlock _bigLabel = LabelText(Big);
    private readonly TextBlock _smallValue = ValueText(Small);
    private readonly TextBlock _smallLabel = LabelText(Small);
    private DashPalette _palette = DashPalette.Dark;
    private DialReading _big = new(0, "0", "%", "CPU");
    private DialReading _small = new(0, "0", "%", "MEM");

    internal DashFace()
    {
        Width = DesignWidth;
        Height = DesignHeight;
        Build();
    }

    /// <summary>The big dial's needle angle, without any glide in progress. Test-only.</summary>
    internal double BigNeedleAngle => _bigNeedle.Angle;

    /// <summary>The small dial's needle angle, without any glide in progress. Test-only.</summary>
    internal double SmallNeedleAngle => _smallNeedle.Angle;

    internal string BigText => new TextRange(_bigValue.ContentStart, _bigValue.ContentEnd).Text;

    internal string SmallText => new TextRange(_smallValue.ContentStart, _smallValue.ContentEnd).Text;

    internal string BigLabelText => _bigLabel.Text;

    internal string SmallLabelText => _smallLabel.Text;

    internal Brush BigValueBrush => _bigValue.Foreground;

    internal Brush SmallValueBrush => _smallValue.Foreground;

    internal DashPalette Palette => _palette;

    /// <summary>Redraws the faces, bezels and scales in new colours, keeping the readings.</summary>
    internal void Paint(DashPalette palette)
    {
        _palette = palette;
        Build();
        Show(_big, _small, animate: false);
    }

    /// <summary>Points the needles at new readings and updates the numbers. With animate, the needles glide.</summary>
    internal void Show(DialReading big, DialReading small, bool animate)
    {
        _big = big;
        _small = small;
        Aim(_bigNeedle, Big.AngleFor(big.Percent), animate);
        Aim(_smallNeedle, Small.AngleFor(small.Percent), animate);
        Write(_bigValue, _bigLabel, Big, big);
        Write(_smallValue, _smallLabel, Small, small);
    }

    private void Build()
    {
        Children.Clear();
        Faces(Big);
        Scale(Big);
        Add(_bigValue, _bigLabel);
        Needle(Big, _bigNeedle);

        // The cut-out ring, then the small dial on top of the big one's edge.
        Children.Add(Circle(Small.X, Small.Y, Small.Radius + 6, _palette.Cutout));
        Faces(Small);
        Scale(Small);
        Add(_smallValue, _smallLabel);
        Needle(Small, _smallNeedle);
    }

    private void Add(params UIElement[] elements)
    {
        foreach (var element in elements)
        {
            if (VisualTreeHelper.GetParent(element) is Panel panel)
            {
                panel.Children.Remove(element);
            }

            Children.Add(element);
        }
    }

    private void Faces(Dial d)
    {
        Children.Add(Circle(d.X, d.Y, d.Radius + d.BezelWidth / 2, _palette.Bezel));
        Children.Add(Circle(d.X, d.Y, d.Radius - d.BezelWidth / 2, _palette.Face));
    }

    /// <summary>A tick every 5, longer every <see cref="Dial.Major"/>, numerals every 20, and a red-line arc from 75.</summary>
    private void Scale(Dial d)
    {
        Children.Add(new Path
        {
            Data = Arc(d.X, d.Y, d.Radius - 3, d.AngleFor(DashSettings.HotAt), d.AngleFor(100)),
            Stroke = _palette.RedLine,
            StrokeThickness = 5,
        });

        for (var v = 0; v <= 100; v += 5)
        {
            var angle = d.AngleFor(v);
            var major = v % d.Major == 0;
            var (x0, y0) = Polar(d.X, d.Y, d.Radius - (major ? 11 : 6), angle);
            var (x1, y1) = Polar(d.X, d.Y, d.Radius, angle);
            Children.Add(new Line
            {
                X1 = x0, Y1 = y0, X2 = x1, Y2 = y1,
                Stroke = major ? (v >= DashSettings.HotAt ? _palette.Hot : _palette.Tick) : _palette.Minor,
                StrokeThickness = major ? 2 : 1.2,
                StrokeStartLineCap = PenLineCap.Round,
                StrokeEndLineCap = PenLineCap.Round,
            });

            if (d.Numerals && major && v % 20 == 0)
            {
                var (nx, ny) = Polar(d.X, d.Y, d.Radius - 20, angle);
                var numeral = new TextBlock
                {
                    Text = v.ToString(System.Globalization.CultureInfo.InvariantCulture),
                    FontSize = 10,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = _palette.Numerals,
                    Width = 30,
                    TextAlignment = TextAlignment.Center,
                };
                SetLeft(numeral, nx - 15);
                SetTop(numeral, ny - 7);
                Children.Add(numeral);
            }
        }
    }

    private void Needle(Dial d, RotateTransform turn)
    {
        Children.Add(new Line
        {
            X1 = d.X, Y1 = d.Y + d.Tail, X2 = d.X, Y2 = d.Y - d.NeedleLength,
            Stroke = _palette.Needle,
            StrokeThickness = d.NeedleWidth,
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            RenderTransform = turn,
        });
        var hub = Circle(d.X, d.Y, d.HubRadius, _palette.Hub);
        hub.Stroke = _palette.Needle;
        hub.StrokeThickness = 2;
        Children.Add(hub);
    }

    private void Write(TextBlock value, TextBlock label, Dial d, DialReading reading)
    {
        value.Inlines.Clear();
        value.Inlines.Add(new Run(reading.Number));
        if (reading.Unit.Length > 0)
        {
            value.Inlines.Add(new Run(reading.Unit) { FontSize = d.ReadSize * 0.55 });
        }

        value.Foreground = reading.IsHot ? _palette.Hot : _palette.Main;
        label.Text = reading.Label;
        label.Foreground = _palette.Numerals;
    }

    private static TextBlock ValueText(Dial d)
    {
        var text = new TextBlock { FontSize = d.ReadSize, FontWeight = FontWeights.Bold, Width = 120, TextAlignment = TextAlignment.Center };
        SetLeft(text, d.ReadX - 60);
        SetTop(text, d.ReadY - d.ReadSize * 1.06);
        return text;
    }

    private static TextBlock LabelText(Dial d)
    {
        var size = d.ReadSize * 0.45;
        var text = new TextBlock { FontSize = size, FontWeight = FontWeights.SemiBold, Width = 80, TextAlignment = TextAlignment.Center };
        SetLeft(text, d.ReadX - 40);
        SetTop(text, d.ReadY + d.LabelGap - size * 1.06);
        return text;
    }

    private static void Aim(RotateTransform turn, double angle, bool animate)
    {
        if (animate)
        {
            turn.BeginAnimation(RotateTransform.AngleProperty, new DoubleAnimation(angle, Glide) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        }
        else
        {
            turn.BeginAnimation(RotateTransform.AngleProperty, null);
        }

        // The base value too, so it's right when the glide ends (and for tests, which don't run animations).
        turn.Angle = angle;
    }

    private static Ellipse Circle(double x, double y, double r, Brush fill)
    {
        var circle = new Ellipse { Width = r * 2, Height = r * 2, Fill = fill };
        SetLeft(circle, x - r);
        SetTop(circle, y - r);
        return circle;
    }

    /// <summary>A point on a circle; 0 degrees is 12 o'clock, going clockwise.</summary>
    internal static (double X, double Y) Polar(double x, double y, double r, double degrees)
    {
        var a = (degrees - 90) * Math.PI / 180;
        return (x + r * Math.Cos(a), y + r * Math.Sin(a));
    }

    private static Geometry Arc(double x, double y, double r, double from, double to)
    {
        var (x0, y0) = Polar(x, y, r, from);
        var (x1, y1) = Polar(x, y, r, to);
        var figure = new PathFigure { StartPoint = new System.Windows.Point(x0, y0), IsClosed = false };
        figure.Segments.Add(new ArcSegment(new System.Windows.Point(x1, y1), new Size(r, r), 0, to - from > 180, SweepDirection.Clockwise, true));
        var geometry = new PathGeometry([figure]);
        geometry.Freeze();
        return geometry;
    }
}
