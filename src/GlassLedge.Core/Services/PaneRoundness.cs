using System.Globalization;

namespace GlassLedge.Core.Services;

/// <summary>Owns the valid range for a pane's corner roundness, and the inset math its glass layers use.</summary>
public static class PaneRoundness
{
    /// <summary>The least rounded a pane's corners can be (square).</summary>
    public const double Min = 0;

    /// <summary>The most rounded a pane's corners can be.</summary>
    public const double Max = 40;

    /// <summary>The card's own border thickness, which its inner glass layers are inset by.</summary>
    public const double BorderInset = 2;

    /// <summary>Keeps a roundness value within <see cref="Min"/> and <see cref="Max"/>.</summary>
    public static double Clamp(double value) => Math.Clamp(value, Min, Max);

    /// <summary>
    /// The radius a layer inset by <paramref name="inset"/> from an outer radius of
    /// <paramref name="outerRadius"/> should use, never negative.
    /// </summary>
    public static double Inset(double outerRadius, double inset) => Math.Max(0, outerRadius - inset);

    /// <summary>
    /// Parses typed text as a roundness value, clamped to <see cref="Min"/>–<see cref="Max"/>. False, with
    /// <paramref name="value"/> left at 0, for anything that doesn't parse as a finite number — including
    /// "NaN" and "Infinity", which <see cref="double.TryParse(string?, out double)"/> itself accepts, but
    /// which a <c>Slider</c> bound to this value would throw on.
    /// </summary>
    public static bool TryParse(string? text, out double value)
    {
        if (!double.TryParse(text, NumberStyles.Float, CultureInfo.InvariantCulture, out var parsed) || !double.IsFinite(parsed))
        {
            value = 0;
            return false;
        }

        value = Clamp(parsed);
        return true;
    }
}
