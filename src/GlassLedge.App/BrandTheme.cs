using System.Windows;
using GlassLedge.Core.Models;

namespace GlassLedge.App;

/// <summary>
/// Publishes the GlassLedge brand brushes (see <see cref="BrandPalette"/>) as resources for the dialogs and
/// menus. App-level resources follow the Windows light/dark setting; a dialog also applies them to its own
/// resources so it looks right wherever it is created. Widgets use <see cref="WidgetTheme"/> instead.
/// </summary>
internal static class BrandTheme
{
    public const string PageBrushKey = "BrandPageBrush";
    public const string TextBrushKey = "BrandTextBrush";
    public const string SecondaryTextBrushKey = "BrandSecondaryTextBrush";
    public const string RowBrushKey = "BrandRowBrush";
    public const string HairlineBrushKey = "BrandHairlineBrush";
    public const string FooterBrushKey = "BrandFooterBrush";
    public const string FocusBrushKey = "BrandFocusBrush";
    public const string MenuBrushKey = "BrandMenuBrush";

    // A menu row under the mouse or keyboard: the text colour at 10% over the menu, or the system highlight pair in High Contrast.
    public const string MenuHoverBrushKey = "BrandMenuHoverBrush";
    public const string MenuHoverTextBrushKey = "BrandMenuHoverTextBrush";

    // The primary button and switches: deep indigo with white text in light mode, periwinkle with night text in dark.
    public const string PrimaryBrushKey = "BrandPrimaryBrush";
    public const string PrimaryHoverBrushKey = "BrandPrimaryHoverBrush";
    public const string PrimaryPressedBrushKey = "BrandPrimaryPressedBrush";
    public const string OnPrimaryBrushKey = "BrandOnPrimaryBrush";
    public const string OnPrimaryFocusBrushKey = "BrandOnPrimaryFocusBrush";

    /// <summary>Applies the palette for the current Windows light/dark setting, or the system colours in High Contrast.</summary>
    public static void Apply(ResourceDictionary resources)
    {
        if (!SystemParameters.HighContrast)
        {
            Apply(resources, BrandPalette.For(WidgetTheme.IsWindowsLightTheme()));
            return;
        }

        // The primary button takes the system highlight pair instead of the brand indigo.
        Apply(resources, BrandPalette.HighContrast(
            WidgetTheme.ToArgb(SystemColors.WindowColor),
            WidgetTheme.ToArgb(SystemColors.WindowTextColor),
            WidgetTheme.ToArgb(SystemColors.HotTrackColor),
            WidgetTheme.ToArgb(SystemColors.HighlightColor),
            WidgetTheme.ToArgb(SystemColors.HighlightTextColor)));
    }

    public static void Apply(ResourceDictionary resources, BrandPalette palette)
    {
        ArgumentNullException.ThrowIfNull(palette);

        resources[PageBrushKey] = WidgetTheme.ToBrush(palette.Page);
        resources[TextBrushKey] = WidgetTheme.ToBrush(palette.Text);
        resources[SecondaryTextBrushKey] = WidgetTheme.ToBrush(palette.SecondaryText);
        resources[RowBrushKey] = WidgetTheme.ToBrush(palette.Row);
        resources[HairlineBrushKey] = WidgetTheme.ToBrush(palette.Hairline);
        resources[FooterBrushKey] = WidgetTheme.ToBrush(palette.Footer);
        resources[FocusBrushKey] = WidgetTheme.ToBrush(palette.Focus);
        resources[MenuBrushKey] = WidgetTheme.ToBrush(palette.Menu);
        if (SystemParameters.HighContrast)
        {
            resources[MenuHoverBrushKey] = WidgetTheme.ToBrush(palette.Primary);
            resources[MenuHoverTextBrushKey] = WidgetTheme.ToBrush(palette.OnPrimary);
        }
        else
        {
            resources[MenuHoverBrushKey] = WidgetTheme.ToBrush((palette.Text & 0x00FFFFFFu) | 0x1A000000u);
            resources[MenuHoverTextBrushKey] = WidgetTheme.ToBrush(palette.Text);
        }

        resources[PrimaryBrushKey] = WidgetTheme.ToBrush(palette.Primary);
        resources[PrimaryHoverBrushKey] = WidgetTheme.ToBrush(palette.PrimaryHover);
        resources[PrimaryPressedBrushKey] = WidgetTheme.ToBrush(palette.PrimaryPressed);
        resources[OnPrimaryBrushKey] = WidgetTheme.ToBrush(palette.OnPrimary);
        resources[OnPrimaryFocusBrushKey] = WidgetTheme.ToBrush(palette.OnPrimaryFocus);
    }
}
