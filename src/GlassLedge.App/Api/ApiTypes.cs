using GlassLedge.Core.Models;
using HotChocolate;

namespace GlassLedge.App.Api;

// The GraphQL types of the plugin API (docs/plugins/graphql-api.md). Hot Chocolate builds the schema from these
// records: property names become camelCase fields, enum values UPPER_SNAKE_CASE. The SDK's records
// (src/GlassLedge.PluginSdk/ApiTypes.cs) mirror them; change both together.

/// <summary>Where a widget sits on the desktop, in device-independent pixels.</summary>
[GraphQLName("Position")]
public sealed record PositionInfo(double X, double Y);

/// <summary>A width and height in device-independent pixels.</summary>
[GraphQLName("BoxSize")]
public sealed record BoxSizeInfo(double Width, double Height);

/// <summary>One size tier and the contents size it gives the widget.</summary>
[GraphQLName("SizeTier")]
public sealed record SizeTierInfo(WidgetSize Tier, double Width, double Height, bool IsCurrent);

/// <summary>The answer to <c>sizes</c>: the size the widget has now and, if it is resizable, every tier on offer.</summary>
[GraphQLName("Sizes")]
public sealed record SizesInfo(
    [property: GraphQLDescription("True when the plugin lists `sizes` in plugin.json, giving the widget a Size menu.")] bool Resizable,
    [property: GraphQLDescription("The widget's tier, or null when it isn't resizable.")] WidgetSize? Current,
    [property: GraphQLDescription("The contents size right now (GlassLedge's glass, if any, is drawn around it).")] BoxSizeInfo CurrentSize,
    [property: GraphQLDescription("All four tiers: GlassLedge's defaults, with the plugin's own sizes in their place.")] IReadOnlyList<SizeTierInfo> Tiers);

/// <summary>The colours of a widget's glass, as <c>#AARRGGBB</c>. They already allow for light/dark, High Contrast, the wallpaper and the chosen colour.</summary>
[GraphQLName("Theme")]
public sealed record ThemeInfo(
    string Tint,
    string Border,
    string Text,
    string SecondaryText,
    string Tile,
    string TileHover,
    string Accent,
    string GlossVeil,
    string Gloss,
    string GlossBounce,
    string GlossStreak,
    [property: GraphQLDescription("Draw the gloss layers (the person's Glossy choice, off in High Contrast and with no card).")] bool Glossy,
    [property: GraphQLDescription("Draw the glass card. False for a `chrome: \"none\"` plugin, except in High Contrast.")] bool Card,
    bool HighContrast);

/// <summary>An item in a widget's right-click menu.</summary>
[GraphQLName("MenuItem")]
public sealed record MenuItemInfo(
    string Id,
    string Label,
    bool Enabled,
    bool? Checked,
    bool IsSeparator,
    MenuItemSource Source,
    string? ToolTip,
    IReadOnlyList<MenuItemInfo>? Children)
{
    internal static MenuItemInfo From(WidgetMenuItem item) => new(
        item.Id, item.Label, item.Enabled, item.Checked, item.IsSeparator, item.Source, item.ToolTip,
        item.Children?.Select(From).ToList());

    internal static IReadOnlyList<MenuItemInfo> From(IReadOnlyList<WidgetMenuItem> items) => items.Select(From).ToList();
}

/// <summary>An item a plugin adds to its widget's menu with <c>mergeMenu</c>.</summary>
[GraphQLName("MenuItemInput")]
public sealed record MenuItemInput(
    string Id,
    string? Label = null,
    bool Enabled = true,
    bool? Checked = null,
    bool IsSeparator = false,
    string? ToolTip = null,
    IReadOnlyList<MenuItemInput>? Children = null)
{
    internal WidgetMenuItem ToModel() => IsSeparator
        ? WidgetMenuItem.Separator(MenuItemSource.Plugin)
        : new WidgetMenuItem(Id, Label ?? "", Enabled, Checked, Children?.Select(child => child.ToModel()).ToList(), MenuItemSource.Plugin, ToolTip: ToolTip);
}

/// <summary>Everything about the calling widget in one answer.</summary>
[GraphQLName("Widget")]
public sealed record WidgetInfo(
    Guid Id,
    string PluginId,
    [property: GraphQLDescription("The plugin's name from plugin.json.")] string Name,
    PositionInfo Position,
    SizesInfo Sizes,
    ThemeInfo Theme,
    [property: GraphQLDescription("False while the person has used Hide all.")] bool Visible,
    [property: GraphQLDescription("The menu the person sees: the plugin's items merged with GlassLedge's, as last set by `mergeMenu`.")] IReadOnlyList<MenuItemInfo> Menu);

/// <summary>What kind of widget a <see cref="WidgetSummary"/> describes.</summary>
public enum WidgetKind
{
    /// <summary>A folder widget.</summary>
    Folder,

    /// <summary>A plugin widget.</summary>
    Plugin,
}

/// <summary>One widget on the desktop, of any kind, as other plugins may see it: where it is and how big.</summary>
public sealed record WidgetSummary(
    Guid Id,
    WidgetKind Kind,
    [property: GraphQLDescription("The plugin's id, for a plugin widget; null for a folder widget.")] string? PluginId,
    PositionInfo Position,
    BoxSizeInfo Size,
    [property: GraphQLDescription("Pinned above every window (Layer > Always on top).")] bool AlwaysOnTop);

/// <summary>What happened, in a <see cref="WidgetEvent"/>.</summary>
public enum WidgetEventKind
{
    /// <summary>The glass colours changed; <c>theme</c> holds the new ones.</summary>
    ThemeChanged,

    /// <summary>The person picked a size; <c>sizes</c> holds the new size.</summary>
    SizeChanged,

    /// <summary>GlassLedge moved the widget; <c>position</c> holds where.</summary>
    PositionChanged,

    /// <summary>Hide all or Show all; <c>visible</c> says which.</summary>
    VisibilityChanged,

    /// <summary>The person chose one of the plugin's own menu items; <c>menuItemId</c> says which.</summary>
    MenuItemClicked,

    /// <summary>The person chose this widget in the tray's Go to widget: take keyboard focus.</summary>
    FocusRequested,

    /// <summary>The widget was removed, plugins were turned off, or GlassLedge is exiting. Exit within 2 seconds.</summary>
    Closing,
}

/// <summary>One message from GlassLedge to a widget's program, from the <c>widgetEvents</c> subscription.</summary>
public sealed record WidgetEvent(
    WidgetEventKind Kind,
    ThemeInfo? Theme = null,
    SizesInfo? Sizes = null,
    PositionInfo? Position = null,
    string? MenuItemId = null,
    bool? Visible = null);
