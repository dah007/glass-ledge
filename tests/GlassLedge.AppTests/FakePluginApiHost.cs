using GlassLedge.App.Api;
using GlassLedge.Core.Models;
using GlassLedge.Core.Services;

namespace GlassLedge.AppTests;

/// <summary>
/// Stands in for the app behind the plugin API: a few widgets with positions, a fixed default menu, and a record
/// of what plugins asked for. The rules it applies (menu validation, size tiers) are the real Core ones.
/// </summary>
internal sealed class FakePluginApiHost : IPluginApiHost
{
    internal static readonly IReadOnlyList<WidgetMenuItem> DefaultMenu =
    [
        new("color", "Color…"),
        new("size", "Size", Children: [new("size.small", "Small", Checked: false), new("size.medium", "Medium", Checked: true)]),
        WidgetMenuItem.Separator(),
        new("remove", "Remove widget"),
    ];

    private static readonly PluginManifest Manifest = new(
        "clock", "Clock", "1.0.0", null, null, 2, "Clock.exe", null, PluginChrome.None,
        new Dictionary<WidgetSize, PluginSize> { [WidgetSize.Medium] = new(600, 230) });

    private static readonly ThemeInfo Theme = new(
        "#CC1B1F36", "#E6FFFFFF", "#FFFFFFFF", "#CCFFFFFF", "#33FFFFFF", "#55FFFFFF", "#FFFFB000",
        "#10000000", "#40FFFFFF", "#10FFFFFF", "#20FFFFFF", Glossy: false, Card: false, HighContrast: false);

    /// <summary>Widget positions by id: plugin widgets and a folder widget.</summary>
    internal Dictionary<Guid, PositionInfo> Positions { get; } = [];

    /// <summary>The plugin items each widget last set, and whether GlassLedge's menu was included.</summary>
    internal Dictionary<Guid, (IReadOnlyList<WidgetMenuItem> Items, bool IncludeDefault)> Menus { get; } = [];

    internal List<(Guid Widget, string Id)> Invoked { get; } = [];

    internal List<string> OpenedUris { get; } = [];

    public Task<WidgetInfo> GetWidgetAsync(Guid widgetId) => Task.FromResult(Describe(widgetId));

    public Task<IReadOnlyList<MenuItemInfo>> GetDefaultMenuAsync(Guid widgetId) =>
        Task.FromResult(MenuItemInfo.From(DefaultMenu));

    public Task<SizesInfo> GetSizesAsync(Guid widgetId) => Task.FromResult(Sizes());

    public Task<ThemeInfo> GetThemeAsync(Guid widgetId) => Task.FromResult(Theme);

    public Task<PositionInfo?> GetPositionAsync(Guid widgetId) =>
        Task.FromResult(Positions.TryGetValue(widgetId, out var position) ? position : null);

    public Task<IReadOnlyList<WidgetSummary>> GetWidgetsAsync() =>
        Task.FromResult<IReadOnlyList<WidgetSummary>>(Positions
            .Select(pair => new WidgetSummary(pair.Key, WidgetKind.Plugin, "clock", pair.Value, new BoxSizeInfo(600, 230), false))
            .ToList());

    public Task<IReadOnlyList<MenuItemInfo>> MergeMenuAsync(Guid widgetId, IReadOnlyList<MenuItemInput> items, bool includeDefault)
    {
        var models = items.Select(item => item.ToModel()).ToList();
        var errors = WidgetMenuMerge.Validate(models, DefaultMenu);
        if (errors.Count > 0)
        {
            throw new PluginApiException(string.Join(" ", errors));
        }

        Menus[widgetId] = (models, includeDefault);
        return Task.FromResult(MenuItemInfo.From(WidgetMenuMerge.Merge(models, DefaultMenu, includeDefault)));
    }

    public Task<bool> InvokeMenuItemAsync(Guid widgetId, string id)
    {
        var known = WidgetMenuMerge.Find(DefaultMenu, id) is { Children: null };
        if (known)
        {
            Invoked.Add((widgetId, id));
        }

        return Task.FromResult(known);
    }

    public Task<WidgetInfo> RegisterWindowAsync(Guid widgetId, long hwnd) =>
        hwnd == 0 ? throw new PluginApiException("That window doesn't belong to this plugin's program.") : GetWidgetAsync(widgetId);

    public Task<PositionInfo> ReportMoveAsync(Guid widgetId, double x, double y)
    {
        var placed = new PositionInfo(Math.Max(0, x), Math.Max(0, y)); // "keeps it on screen"
        Positions[widgetId] = placed;
        return Task.FromResult(placed);
    }

    public Task<bool> OpenMenuAsync(Guid widgetId) => Task.FromResult(true);

    public bool OpenUri(string uri)
    {
        OpenedUris.Add(uri);
        return uri.StartsWith("https://", StringComparison.Ordinal);
    }

    public Task<bool> RestackAsync() => Task.FromResult(true);

    private WidgetInfo Describe(Guid widgetId)
    {
        var position = Positions.TryGetValue(widgetId, out var known) ? known : throw new PluginApiException("This widget is no longer running.");
        var menu = Menus.TryGetValue(widgetId, out var own) ? WidgetMenuMerge.Merge(own.Items, DefaultMenu, own.IncludeDefault) : DefaultMenu;
        return new WidgetInfo(widgetId, "clock", "Clock", position, Sizes(), Theme, true, MenuItemInfo.From(menu));
    }

    private static SizesInfo Sizes()
    {
        var tiers = PluginSizes.Tiers(Manifest, WidgetSize.Medium)
            .Select(tier => new SizeTierInfo(tier.Tier, tier.Size.Width, tier.Size.Height, tier.IsCurrent))
            .ToList();
        return new SizesInfo(true, WidgetSize.Medium, new BoxSizeInfo(600, 230), tiers);
    }
}
