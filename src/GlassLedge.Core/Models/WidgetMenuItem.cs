namespace GlassLedge.Core.Models;

/// <summary>Who an item in a widget's right-click menu belongs to.</summary>
public enum MenuItemSource
{
    /// <summary>One of GlassLedge's own items (Color…, Size, Layer, Remove widget, Exit and so on).</summary>
    Default,

    /// <summary>An item the plugin added with <c>mergeMenu</c>. Choosing it sends the plugin a <c>MENU_ITEM_CLICKED</c> event.</summary>
    Plugin,
}

/// <summary>
/// One entry in a widget's right-click menu, as the plugin API describes it. The same shape is used for
/// GlassLedge's default menu, a plugin's own items, and the merged menu the person sees.
/// </summary>
/// <param name="Id">Identifies the item. Default items use ids such as <c>color</c> or <c>layer.toFront</c>; separators use <c>separator</c>.</param>
/// <param name="Label">What the menu shows. Empty for a separator.</param>
/// <param name="Enabled">False greys the item out.</param>
/// <param name="Checked">True or false for an item with a check mark; null for an item that has none.</param>
/// <param name="Children">A submenu, or null. Choosing an item with children does nothing itself.</param>
/// <param name="Source">Whether GlassLedge or the plugin supplied the item.</param>
/// <param name="IsSeparator">A dividing line rather than an item.</param>
/// <param name="ToolTip">Optional hint shown when the mouse rests on the item.</param>
public sealed record WidgetMenuItem(
    string Id,
    string Label,
    bool Enabled = true,
    bool? Checked = null,
    IReadOnlyList<WidgetMenuItem>? Children = null,
    MenuItemSource Source = MenuItemSource.Default,
    bool IsSeparator = false,
    string? ToolTip = null)
{
    /// <summary>The id every separator has.</summary>
    public const string SeparatorId = "separator";

    /// <summary>A dividing line.</summary>
    public static WidgetMenuItem Separator(MenuItemSource source = MenuItemSource.Default) =>
        new(SeparatorId, "", Source: source, IsSeparator: true);

    /// <summary>This item and every item below it, depth first.</summary>
    public IEnumerable<WidgetMenuItem> SelfAndDescendants()
    {
        yield return this;
        foreach (var child in Children ?? [])
        {
            foreach (var item in child.SelfAndDescendants())
            {
                yield return item;
            }
        }
    }
}
