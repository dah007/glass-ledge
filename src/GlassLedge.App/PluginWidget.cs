using System.Diagnostics;
using System.Windows;
using GlassLedge.App.Api;
using GlassLedge.Core.Models;
using GlassLedge.Core.Services;

namespace GlassLedge.App;

/// <summary>
/// GlassLedge's side of one plugin widget. The plugin's own program draws the window; this holds what the app
/// owns: the saved settings, the running program and its token, the window handle once registered, and the
/// plugin's own menu items. It takes part in layering like any widget, through the registered window handle.
/// </summary>
internal sealed class PluginWidget : ILayeredWidget
{
    /// <summary>The card's border (2) and padding (10) on each side, added only when the widget has a card.</summary>
    internal const double GlassInset = 24;

    internal PluginWidget(PluginWidgetSettings settings, DiscoveredPlugin plugin)
    {
        Settings = settings;
        Plugin = plugin;
    }

    internal PluginWidgetSettings Settings { get; }

    internal DiscoveredPlugin Plugin { get; }

    internal PluginManifest Manifest => Plugin.Manifest;

    /// <summary>The plugin's program for this widget, while it runs.</summary>
    internal Process? Process { get; set; }

    /// <summary>The token handed to <see cref="Process"/>, revoked when it stops.</summary>
    internal string? Token { get; set; }

    /// <summary>The window the program registered with <c>registerWindow</c>; zero until then.</summary>
    internal IntPtr Handle { get; set; }

    /// <summary>True once the program has been told to close (or was stopped); its exit is then expected.</summary>
    internal bool Stopping { get; set; }

    /// <summary>The plugin's own menu items from <c>mergeMenu</c>, and whether GlassLedge's menu follows them.</summary>
    internal IReadOnlyList<WidgetMenuItem> PluginMenuItems { get; set; } = [];

    internal bool IncludeDefaultMenu { get; set; } = true;

    /// <summary>A colour being tried in the open colour picker, shown live; null when the picker is closed.</summary>
    internal uint? PreviewColor { get; set; }

    /// <summary>Whether the widget draws GlassLedge's card right now (High Contrast always brings it back).</summary>
    internal bool HasCard => !Manifest.Chrome.IsChromeless(SystemParameters.HighContrast);

    /// <summary>The widget's size tier, or null when its plugin isn't resizable.</summary>
    internal WidgetSize? SizeTier => PluginSizes.CurrentTier(Manifest, Settings.Size);

    /// <summary>The contents size right now.</summary>
    internal PluginSize ContentsSize => PluginSizes.Current(Manifest, Settings.Size);

    /// <summary>The whole window's size: the contents plus the card, if there is one.</summary>
    internal (double Width, double Height) OuterSize
    {
        get
        {
            var inset = HasCard ? GlassInset : 0;
            return (ContentsSize.Width + inset, ContentsSize.Height + inset);
        }
    }

    internal uint? SavedColor =>
        ColorMath.TryParseHex(Settings.BackgroundColor, out var argb, out _) ? argb : null;

    Guid ILayeredWidget.WidgetId => Settings.Id;

    ScreenRect ILayeredWidget.Bounds
    {
        get
        {
            var (width, height) = OuterSize;
            return new ScreenRect(Settings.Left, Settings.Top, width, height);
        }
    }

    IntPtr ILayeredWidget.LayerHandle => Handle;

    bool ILayeredWidget.AlwaysOnTop
    {
        get => Settings.AlwaysOnTop;
        set => Settings.AlwaysOnTop = value;
    }

    internal PositionInfo Position => new(Settings.Left, Settings.Top);

    internal SizesInfo Sizes => new(
        PluginSizes.IsResizable(Manifest),
        SizeTier,
        new BoxSizeInfo(ContentsSize.Width, ContentsSize.Height),
        PluginSizes.Tiers(Manifest, SizeTier)
            .Select(tier => new SizeTierInfo(tier.Tier, tier.Size.Width, tier.Size.Height, tier.IsCurrent))
            .ToList());

    /// <summary>
    /// Keeps the widget on the screen (some part of it inside the desktop), as folder widgets are kept. Returns
    /// true when that moved it. The settings are updated; saving is the caller's job.
    /// </summary>
    internal bool KeepOnScreen()
    {
        var desktop = new ScreenRect(
            SystemParameters.VirtualScreenLeft,
            SystemParameters.VirtualScreenTop,
            SystemParameters.VirtualScreenWidth,
            SystemParameters.VirtualScreenHeight);
        var (width, height) = OuterSize;
        var (left, top) = WindowPlacement.EnsureVisible(Settings.Left, Settings.Top, width, height, desktop);
        var moved = left != Settings.Left || top != Settings.Top;
        (Settings.Left, Settings.Top) = (left, top);
        return moved;
    }
}
