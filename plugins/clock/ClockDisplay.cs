using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using GlassLedge.PluginApi;

namespace GlassLedge.Plugins.Clock;

/// <summary>
/// The whole clock on a 160 x 160 square: the chosen face, then (for faces that don't show it themselves) a
/// date line, then the caption. The face shrinks to make room for the lines under it. Used by the pane and by
/// the settings window's preview, so both always look the same.
/// </summary>
internal sealed class ClockDisplay : Grid
{
    internal const double Size = 160;

    private readonly Viewbox _faceBox = new() { Stretch = Stretch.Uniform };
    private readonly TextBlock _date = Line(12);
    private readonly TextBlock _caption = Line(13);
    private ClockSettings _settings = ClockSettings.Default;
    private DateTime _time = DateTime.Now;

    internal ClockDisplay()
    {
        Width = Size;
        Height = Size;
        RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        Children.Add(_faceBox);
        SetRow(_date, 1);
        SetRow(_caption, 2);
        Children.Add(_date);
        Children.Add(_caption);
        Face = Create(ClockFaceKind.Digital);
        _faceBox.Child = Face.Element;
    }

    internal IClockFace Face { get; private set; }

    internal TextBlock DateLine => _date;

    internal TextBlock CaptionLine => _caption;

    /// <summary>Applies settings: switches face if needed, repaints and redraws the current time.</summary>
    internal void Apply(ClockSettings settings, bool highContrast)
    {
        _settings = settings;
        if (Face.Kind != settings.Face)
        {
            Face = Create(settings.Face);
            _faceBox.Child = Face.Element;
        }

        if (highContrast)
        {
            Face.PaintHighContrast();
            PluginTheme.Bind(_date, TextBlock.ForegroundProperty, PluginTheme.SecondaryText);
            PluginTheme.Bind(_caption, TextBlock.ForegroundProperty, PluginTheme.Text);
            Effect = null;
        }
        else
        {
            Face.Paint(settings.Colors);
            _date.Foreground = new SolidColorBrush(ClockColors.Faded(settings.Colors.Text, 0.8));
            _caption.Foreground = new SolidColorBrush(settings.Colors.Text);
            Effect = new DropShadowEffect { Color = Colors.Black, Opacity = 0.45, BlurRadius = 8, ShadowDepth = 1 };
        }

        _caption.Text = settings.Caption.Trim();
        _caption.Visibility = _caption.Text.Length > 0 ? Visibility.Visible : Visibility.Collapsed;
        Show(_time);
    }

    internal void Show(DateTime time)
    {
        _time = time;
        Face.Show(time, _settings);
        var showDateLine = _settings.ShowDate && !Face.ShowsOwnDate;
        _date.Text = showDateLine ? ClockSettings.ShortDate(time) : "";
        _date.Visibility = showDateLine ? Visibility.Visible : Visibility.Collapsed;
    }

    internal static IClockFace Create(ClockFaceKind kind) => kind switch
    {
        ClockFaceKind.Orbit => new OrbitFace(),
        ClockFaceKind.Dial => new DialFace(),
        ClockFaceKind.Fill => new FillFace(),
        _ => new DigitalFace(),
    };

    private static TextBlock Line(double size) => new()
    {
        FontSize = size,
        FontWeight = FontWeights.SemiBold,
        TextAlignment = TextAlignment.Center,
        TextTrimming = TextTrimming.CharacterEllipsis,
        Margin = new Thickness(6, 1, 6, 1),
    };
}
