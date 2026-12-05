using System.Text.Json;
using System.Text.Json.Serialization;

namespace GlassLedge.PluginSdk;

/// <summary>Where a widget sits on the desktop, in device-independent pixels (the GraphQL <c>Position</c> type).</summary>
public sealed record WidgetPosition(double X, double Y);

/// <summary>A width and height in device-independent pixels (the GraphQL <c>BoxSize</c> type).</summary>
public sealed record BoxSize(double Width, double Height);

/// <summary>One size tier and the contents size it gives this widget (the GraphQL <c>SizeTier</c> type).</summary>
public sealed record SizeTier(WidgetSize Tier, double Width, double Height, bool IsCurrent);

/// <summary>
/// A widget's size: the contents size it has now, and — for a plugin that lists <c>sizes</c> in plugin.json —
/// its tier and every tier on offer (the GraphQL <c>Sizes</c> type, the answer to <c>sizes</c>).
/// </summary>
public sealed record WidgetSizes(bool Resizable, WidgetSize? Current, BoxSize CurrentSize, IReadOnlyList<SizeTier> Tiers);

/// <summary>
/// The colours of a widget's glass, as <c>#AARRGGBB</c> text (the GraphQL <c>Theme</c> type). They already
/// account for Windows light/dark, High Contrast, transparency effects, the wallpaper and the colour the
/// person picked. <see cref="GlassWidgetWindow"/> applies them for you.
/// </summary>
public sealed record WidgetTheme(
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
    bool Glossy,
    bool Card,
    bool HighContrast);

/// <summary>Who an item in the right-click menu belongs to.</summary>
public enum MenuItemSource
{
    /// <summary>One of GlassLedge's own items.</summary>
    Default,

    /// <summary>One the plugin added with <see cref="IWidgetSession.MergeMenuAsync"/>.</summary>
    Plugin,
}

/// <summary>An item in a widget's right-click menu (the GraphQL <c>MenuItem</c> type).</summary>
public sealed record MenuItem(
    string Id,
    string Label,
    bool Enabled,
    bool? Checked,
    bool IsSeparator,
    MenuItemSource Source,
    string? ToolTip,
    IReadOnlyList<MenuItem>? Children);

/// <summary>
/// An item a plugin adds to its widget's right-click menu (the GraphQL <c>MenuItemInput</c> type). When the
/// person chooses it, the session raises <see cref="IWidgetSession.MenuItemClicked"/> with its <see cref="Id"/>.
/// </summary>
/// <param name="Id">Your own id for the item. It can't be one of GlassLedge's ids (such as <c>color</c>) or <c>separator</c>.</param>
/// <param name="Label">What the menu shows.</param>
public sealed record MenuItemInput(string Id, string? Label = null)
{
    /// <summary>False greys the item out.</summary>
    public bool Enabled { get; init; } = true;

    /// <summary>Gives the item a check mark (true or false); null for none.</summary>
    public bool? Checked { get; init; }

    /// <summary>A dividing line instead of an item.</summary>
    public bool IsSeparator { get; init; }

    /// <summary>A hint shown when the mouse rests on the item.</summary>
    public string? ToolTip { get; init; }

    /// <summary>A submenu (one level deep at most).</summary>
    public IReadOnlyList<MenuItemInput>? Children { get; init; }

    /// <summary>A dividing line.</summary>
    public static MenuItemInput Separator() => new("separator") { IsSeparator = true };
}

/// <summary>What happened, in a <see cref="WidgetEvent"/>.</summary>
public enum WidgetEventKind
{
    /// <summary>The glass colours changed: <see cref="WidgetEvent.Theme"/> holds the new ones.</summary>
    ThemeChanged,

    /// <summary>The person picked a size: <see cref="WidgetEvent.Sizes"/> holds the new size.</summary>
    SizeChanged,

    /// <summary>GlassLedge moved the widget (for example to keep it on screen): <see cref="WidgetEvent.Position"/>.</summary>
    PositionChanged,

    /// <summary>Hide all / Show all: <see cref="WidgetEvent.Visible"/> says which.</summary>
    VisibilityChanged,

    /// <summary>The person chose one of the plugin's own menu items: <see cref="WidgetEvent.MenuItemId"/>.</summary>
    MenuItemClicked,

    /// <summary>The person chose this widget in the tray's Go to widget: take keyboard focus.</summary>
    FocusRequested,

    /// <summary>The widget was removed, plugins were turned off, or GlassLedge is exiting. Exit soon.</summary>
    Closing,
}

/// <summary>One message from GlassLedge to the widget (the GraphQL <c>WidgetEvent</c> type, from <c>widgetEvents</c>).</summary>
public sealed record WidgetEvent(
    WidgetEventKind Kind,
    WidgetTheme? Theme,
    WidgetSizes? Sizes,
    WidgetPosition? Position,
    string? MenuItemId,
    bool? Visible);

/// <summary>Everything about the calling widget in one answer (the GraphQL <c>Widget</c> type, from <c>me</c> and <c>registerWindow</c>).</summary>
public sealed record WidgetInfo(
    Guid Id,
    string PluginId,
    string Name,
    WidgetPosition Position,
    WidgetSizes Sizes,
    WidgetTheme Theme,
    bool Visible);

/// <summary>The GraphQL request selections the SDK uses, so every call asks for the same fields.</summary>
internal static class Selections
{
    internal const string Theme = "{ tint border text secondaryText tile tileHover accent glossVeil gloss glossBounce glossStreak glossy card highContrast }";
    internal const string Sizes = "{ resizable current currentSize { width height } tiers { tier width height isCurrent } }";
    internal const string Position = "{ x y }";
    internal const string Widget = "{ id pluginId name position " + Position + " sizes " + Sizes + " theme " + Theme + " visible }";
    internal const string MenuItem = "{ id label enabled checked isSeparator source toolTip children { id label enabled checked isSeparator source toolTip } }";
    internal const string Event = "{ kind theme " + Theme + " sizes " + Sizes + " position " + Position + " menuItemId visible }";
}

/// <summary>JSON settings matching the GraphQL wire format: camelCase fields, enums as <c>UPPER_SNAKE_CASE</c>.</summary>
internal static class ApiJson
{
    internal static JsonSerializerOptions Options { get; } = new(JsonSerializerDefaults.Web)
    {
        Converters = { new JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseUpper) },
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };
}
