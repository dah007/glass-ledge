namespace GlassLedge.Core.Models;

/// <summary>
/// The GlassLedge brand colours for dialogs and menus, as 0xAARRGGBB values. Widgets keep their own glass
/// (<see cref="WidgetPalette"/>); this palette covers everything around them: About, the manager window, the colour
/// picker, the right-click and tray menus.
/// <para>
/// The brand is the Ledge icon (Shelf): a folder pane and a clock pane resting on a coral ledge, on indigo night. Light mode is mist surfaces with indigo-ink
/// text; dark mode is dusk surfaces with white text. The primary button and the switches are indigo (deep
/// indigo with white text on light surfaces, periwinkle with ink text on dark ones). Coral marks focus and
/// warnings: the deep coral on light surfaces, where plain coral would be too faint for text.
/// </para>
/// </summary>
public sealed record BrandPalette(
    uint Page,
    uint Text,
    uint SecondaryText,
    uint Row,
    uint Hairline,
    uint Footer,
    uint Focus,
    uint Menu,
    uint Primary,
    uint PrimaryHover,
    uint PrimaryPressed,
    uint OnPrimary,
    uint OnPrimaryFocus)
{
    /// <summary>Indigo 950: the darkest brand colour, the bottom of the app icon's ground and the dark widget glass.</summary>
    public const uint Night = 0xFF13153D;

    /// <summary>Indigo 700: the top of the app icon's ground.</summary>
    public const uint Indigo = 0xFF2B3080;

    /// <summary>Indigo 900: text on light surfaces.</summary>
    public const uint Ink = 0xFF171A4A;

    /// <summary>Indigo 300: the primary colour on dark surfaces.</summary>
    public const uint Periwinkle = 0xFF949FE3;

    /// <summary>Indigo 600: the primary colour on light surfaces.</summary>
    public const uint DeepIndigo = 0xFF3A45A6;

    /// <summary>The dark dialog surface: night lifted a little so menus and rows can sit above it.</summary>
    public const uint Dusk = 0xFF1B1E36;

    /// <summary>Neutral 50: the light dialog surface.</summary>
    public const uint Mist = 0xFFF6F7FB;

    /// <summary>Indigo 50: the light widget glass.</summary>
    public const uint Frost = 0xFFEEF0FB;

    /// <summary>Coral 500: the ledge in the app icon. Focus and highlights on dark surfaces.</summary>
    public const uint Coral = 0xFFFF6F5E;

    /// <summary>Coral 700: focus, warnings and highlights on light surfaces, where plain coral is too faint.</summary>
    public const uint CoralDeep = 0xFFC13A2B;

    public static readonly BrandPalette Light = new(
        Page: Mist,
        Text: Ink,
        SecondaryText: 0xFF5A5F74,
        Row: 0xB3FFFFFF,
        Hairline: 0x24171A4A,
        Footer: 0x0A171A4A,
        Focus: CoralDeep,
        Menu: 0xFFFFFFFF,
        Primary: DeepIndigo,
        PrimaryHover: 0xFF4B57C0,
        PrimaryPressed: Indigo,
        OnPrimary: 0xFFFFFFFF,
        OnPrimaryFocus: 0xFFFFC2B8);

    public static readonly BrandPalette Dark = new(
        Page: Dusk,
        Text: 0xFFFFFFFF,
        SecondaryText: 0xFFB7BBD6,
        Row: 0x1FFFFFFF,
        Hairline: 0x33949FE3,
        Footer: 0x33000000,
        Focus: Coral,
        Menu: 0xFF23274A,
        Primary: Periwinkle,
        PrimaryHover: 0xFFBCC3EF,
        PrimaryPressed: 0xFF8691DD,
        OnPrimary: Night,
        OnPrimaryFocus: Night);

    /// <summary>
    /// Windows High Contrast: the system window and text colours everywhere, the hot-track colour for keyboard
    /// focus, and the system highlight pair for the primary button (see <c>BrandTheme</c>).
    /// </summary>
    public static BrandPalette HighContrast(uint window, uint windowText, uint hotTrack, uint highlight, uint highlightText)
    {
        var solidWindow = window | 0xFF000000;
        var solidText = windowText | 0xFF000000;
        var solidHighlight = highlight | 0xFF000000;
        var solidHighlightText = highlightText | 0xFF000000;

        return new BrandPalette(
            Page: solidWindow,
            Text: solidText,
            SecondaryText: solidText,
            Row: solidWindow,
            Hairline: solidText,
            Footer: solidWindow,
            Focus: hotTrack | 0xFF000000,
            Menu: solidWindow,
            Primary: solidHighlight,
            PrimaryHover: solidHighlight,
            PrimaryPressed: solidHighlight,
            OnPrimary: solidHighlightText,
            OnPrimaryFocus: solidHighlightText);
    }

    /// <summary>The palette for the Windows light or dark app setting.</summary>
    public static BrandPalette For(bool light) => light ? Light : Dark;
}
