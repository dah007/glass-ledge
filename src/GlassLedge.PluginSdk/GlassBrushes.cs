using System.Globalization;
using System.Windows;
using System.Windows.Media;

namespace GlassLedge.PluginSdk;

/// <summary>
/// Turns a <see cref="WidgetTheme"/> into the brushes <see cref="GlassWidgetWindow"/> and plugin contents use.
/// The gloss recipes match GlassLedge's own folder widgets (src/GlassLedge.App/WidgetTheme.cs); keep the two in step.
/// </summary>
internal static class GlassBrushes
{
    internal const string TintKey = "WidgetTintBrush";
    internal const string GlossVeilKey = "WidgetGlossVeilBrush";
    internal const string GlossKey = "WidgetGlossBrush";
    internal const string GlossStreakKey = "WidgetGlossStreakBrush";

    /// <summary>Puts every brush for <paramref name="theme"/> in <paramref name="resources"/> under its <see cref="PluginTheme"/> key.</summary>
    internal static void Apply(ResourceDictionary resources, WidgetTheme theme)
    {
        resources[TintKey] = Solid(theme.Tint);
        resources[PluginTheme.Border] = Solid(theme.Border);
        resources[PluginTheme.Text] = Solid(theme.Text);
        resources[PluginTheme.SecondaryText] = Solid(theme.SecondaryText);
        resources[PluginTheme.Tile] = Solid(theme.Tile);
        resources[PluginTheme.TileHover] = Solid(theme.TileHover);
        resources[PluginTheme.Accent] = Solid(theme.Accent);
        resources[GlossVeilKey] = Solid(theme.GlossVeil);
        resources[GlossKey] = Gloss(Parse(theme.Gloss), Parse(theme.GlossBounce));
        resources[GlossStreakKey] = Streak(Parse(theme.GlossStreak));
    }

    /// <summary>Reads <c>#AARRGGBB</c> (or <c>#RRGGBB</c>). Anything unreadable becomes transparent rather than throwing.</summary>
    internal static Color Parse(string? hex)
    {
        var digits = hex?.TrimStart('#') ?? "";
        if (digits.Length == 6)
        {
            digits = "FF" + digits;
        }

        return digits.Length == 8 && uint.TryParse(digits, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var argb)
            ? Color.FromArgb((byte)(argb >> 24), (byte)(argb >> 16), (byte)(argb >> 8), (byte)argb)
            : Colors.Transparent;
    }

    private static SolidColorBrush Solid(string hex)
    {
        var brush = new SolidColorBrush(Parse(hex));
        brush.Freeze();
        return brush;
    }

    /// <summary>Glare strongest at the top edge, gone before the middle, then a faint bounce from the bottom edge.</summary>
    private static LinearGradientBrush Gloss(Color glare, Color bounce)
    {
        var brush = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(0, 1) };
        brush.GradientStops.Add(new GradientStop(glare, 0));
        brush.GradientStops.Add(new GradientStop(Scale(glare, 0.32), 0.12));
        brush.GradientStops.Add(new GradientStop(Scale(glare, 0), 0.46));
        brush.GradientStops.Add(new GradientStop(Scale(bounce, 0), 0.86));
        brush.GradientStops.Add(new GradientStop(bounce, 1));
        brush.Freeze();
        return brush;
    }

    /// <summary>A soft diagonal streak across the pane.</summary>
    private static LinearGradientBrush Streak(Color peak)
    {
        var brush = new LinearGradientBrush { StartPoint = new Point(0, 0.2), EndPoint = new Point(1, 0.8) };
        brush.GradientStops.Add(new GradientStop(Scale(peak, 0), 0.30));
        brush.GradientStops.Add(new GradientStop(peak, 0.38));
        brush.GradientStops.Add(new GradientStop(Scale(peak, 0), 0.52));
        brush.Freeze();
        return brush;
    }

    private static Color Scale(Color color, double alphaScale) =>
        Color.FromArgb((byte)Math.Round(color.A * alphaScale), color.R, color.G, color.B);
}
