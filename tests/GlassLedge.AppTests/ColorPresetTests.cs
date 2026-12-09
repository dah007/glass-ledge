using GlassLedge.App;
using GlassLedge.Core.Models;
using GlassLedge.Core.Services;

namespace GlassLedge.AppTests;

public sealed class ColorPresetTests
{
    [Fact]
    public void Presets_AreTwelveDistinctNamedBrandColours()
    {
        var presets = ColorPickerWindow.Presets;

        Assert.Equal(12, presets.Length);
        Assert.Equal(presets.Length, presets.Select(p => p.Name).Distinct(StringComparer.Ordinal).Count());
        Assert.Equal(presets.Length, presets.Select(p => p.Rgb).Distinct().Count());
    }

    [Fact]
    public void Presets_IncludeTheCoreBrandColours()
    {
        var rgb = ColorPickerWindow.Presets.ToDictionary(p => p.Name, p => p.Rgb, StringComparer.Ordinal);

        Assert.Equal(BrandPalette.Coral & 0xFFFFFFu, rgb["Coral"]);
        Assert.Equal(BrandPalette.Night & 0xFFFFFFu, rgb["Night"]);
        Assert.Equal(BrandPalette.Indigo & 0xFFFFFFu, rgb["Indigo"]);
        Assert.Equal(BrandPalette.Periwinkle & 0xFFFFFFu, rgb["Periwinkle"]);
        Assert.Equal(BrandPalette.Ink & 0xFFFFFFu, rgb["Ink"]);
        Assert.Equal(BrandPalette.Mist & 0xFFFFFFu, rgb["Mist"]);
        Assert.Equal(BrandPalette.CoralDeep & 0xFFFFFFu, rgb["Brick"]);
    }

    [Fact]
    public void Presets_EveryOneGetsReadableWidgetText()
    {
        foreach (var (name, rgb) in ColorPickerWindow.Presets)
        {
            var argb = 0xFF000000 | rgb;
            var palette = WidgetPalette.ForBackground(argb);
            var (_, r, g, b) = ColorMath.Split(argb);
            var (_, tr, tg, tb) = ColorMath.Split(palette.Text);

            var ratio = ColorMath.ContrastRatio(
                ColorMath.RelativeLuminance(r, g, b),
                ColorMath.RelativeLuminance(tr, tg, tb));

            Assert.True(ratio >= 4.5, $"{name}: contrast {ratio:F2}");
        }
    }
}
