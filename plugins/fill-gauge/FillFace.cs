using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using GlassLedge.PluginApi;
using Path = System.Windows.Shapes.Path;

namespace GlassLedge.Plugins.FillGauge;

/// <summary>
/// The drawing, on a 160 x 160 canvas: a round glass that fills from the bottom with a softly waved liquid,
/// a lighter wave behind it for depth, and the reading in the middle. The labels are drawn twice, once in
/// the glass's text colour and once in the liquid's, clipped to the liquid, so they read wherever the level
/// crosses them. The level glides to each new reading. Used by the pane and by the colour window's preview.
/// </summary>
internal sealed class FillFace : Canvas
{
    internal const double DesignSize = 160;
    internal const double Center = DesignSize / 2;
    private const double GlassRadius = 64;
    private const double Top = Center - GlassRadius;    // 16
    private const double Bottom = Center + GlassRadius; // 144

    private readonly Ellipse _glass;
    private readonly Ellipse _rim;
    private readonly Path _front;
    private readonly Path _back;
    private readonly TranslateTransform _level = new(0, Bottom);
    private readonly TextBlock _value;
    private readonly TextBlock _label;
    private readonly TextBlock _valueOnLiquid;
    private readonly TextBlock _labelOnLiquid;
    private double _shown = double.NaN;

    internal FillFace()
    {
        Width = DesignSize;
        Height = DesignSize;

        _glass = new Ellipse { Width = GlassRadius * 2, Height = GlassRadius * 2 };
        Place(_glass, Center - GlassRadius, Top);
        Children.Add(_glass);

        // The liquid: a wave across the top, filled down past the bottom, inside a circular clip.
        var liquid = new Canvas { Width = DesignSize, Height = DesignSize, Clip = new EllipseGeometry(new Point(Center, Center), GlassRadius, GlassRadius) };
        _back = new Path { Data = Wave(), Opacity = 0.35, RenderTransform = new TransformGroup { Children = { new TranslateTransform(-10, 4), _level } } };
        _front = new Path { Data = Wave(), RenderTransform = _level };
        liquid.Children.Add(_back);
        liquid.Children.Add(_front);
        Children.Add(liquid);

        _rim = new Ellipse { Width = GlassRadius * 2 + 6, Height = GlassRadius * 2 + 6, StrokeThickness = 3 };
        Place(_rim, Center - GlassRadius - 3, Top - 3);
        Children.Add(_rim);

        (_value, _label) = Labels(this);
        var onLiquid = new Canvas { Width = DesignSize, Height = DesignSize };
        var clip = Wave().Clone();
        clip.Transform = _level;
        onLiquid.Clip = clip;
        (_valueOnLiquid, _labelOnLiquid) = Labels(onLiquid);
        Children.Add(onLiquid);
    }

    /// <summary>The level's top edge, in canvas units, for a fill of 0 to 1: the glass's bottom at 0, its top at 1.</summary>
    internal static double LevelFor(double fraction) => Bottom - (Bottom - Top) * Math.Clamp(fraction, 0, 1);

    /// <summary>The value text currently shown (e.g. "62%" or "n/a"). Test-only.</summary>
    internal string ValueText => _value.Text;

    /// <summary>Shows a reading: <paramref name="fraction"/> sets the level; the two texts go in the middle.</summary>
    internal void Show(double fraction, string value, string label, bool animate)
    {
        _value.Text = _valueOnLiquid.Text = value;
        _label.Text = _labelOnLiquid.Text = label;

        var target = LevelFor(fraction);
        if (target == _shown)
        {
            return;
        }

        _shown = target;
        if (animate)
        {
            _level.BeginAnimation(TranslateTransform.YProperty,
                new DoubleAnimation(target, TimeSpan.FromMilliseconds(600)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        }
        else
        {
            _level.BeginAnimation(TranslateTransform.YProperty, null);
            _level.Y = target;
        }
    }

    /// <summary>The person's colours. <paramref name="hot"/> switches the liquid to the hot colour.</summary>
    internal void Paint(FillColors colors, bool hot)
    {
        var liquid = hot ? colors.Hot : colors.Liquid;
        _glass.Fill = new SolidColorBrush(colors.Face);
        _rim.Stroke = new SolidColorBrush(Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF));
        _front.Fill = _back.Fill = new SolidColorBrush(liquid);
        Brush onGlass = new SolidColorBrush(FillColors.TextOn(colors.Face)), onLiquid = new SolidColorBrush(FillColors.TextOn(liquid));
        _value.Foreground = _label.Foreground = onGlass;
        _valueOnLiquid.Foreground = _labelOnLiquid.Foreground = onLiquid;
        Effect = new DropShadowEffect { Color = Colors.Black, Opacity = 0.4, BlurRadius = 8, ShadowDepth = 1 };
    }

    /// <summary>Windows High Contrast: GlassLedge draws its card, and everything follows its theme brushes.</summary>
    internal void PaintHighContrast()
    {
        _glass.Fill = Brushes.Transparent;
        PluginTheme.Bind(_rim, Shape.StrokeProperty, PluginTheme.Border);
        PluginTheme.Bind(_front, Shape.FillProperty, PluginTheme.Accent);
        PluginTheme.Bind(_back, Shape.FillProperty, PluginTheme.Accent);
        foreach (var text in new[] { _value, _label })
        {
            PluginTheme.Bind(text, TextBlock.ForegroundProperty, PluginTheme.Text);
        }

        foreach (var text in new[] { _valueOnLiquid, _labelOnLiquid })
        {
            text.Foreground = SystemColors.HighlightTextBrush;
        }

        Effect = null;
    }

    /// <summary>The liquid's shape with its surface at y = 0: a gentle wave, wider than the glass, filled 160 units down.</summary>
    private static Geometry Wave()
    {
        var geometry = Geometry.Parse("M -30,0 Q -8,-7 14,0 T 58,0 T 102,0 T 146,0 T 190,0 V 160 H -30 Z");
        geometry.Freeze();
        return geometry;
    }

    private static (TextBlock Value, TextBlock Label) Labels(Canvas canvas)
    {
        var value = new TextBlock { Width = DesignSize, TextAlignment = TextAlignment.Center, FontSize = 26, FontWeight = FontWeights.Bold };
        var label = new TextBlock { Width = DesignSize, TextAlignment = TextAlignment.Center, FontSize = 10, FontWeight = FontWeights.SemiBold };
        Place(value, 0, Center - 22);
        Place(label, 0, Center + 10);
        canvas.Children.Add(value);
        canvas.Children.Add(label);
        return (value, label);
    }

    private static void Place(UIElement element, double left, double top)
    {
        SetLeft(element, left);
        SetTop(element, top);
    }
}
