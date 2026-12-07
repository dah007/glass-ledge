using GlassLedge.Core.Models;

namespace GlassLedge.Core.Services;

/// <summary>
/// The rules behind the plugin API's <c>mergeMenu</c>: what a plugin's own menu items may look like, and how
/// they are combined with GlassLedge's default menu.
/// </summary>
public static class WidgetMenuMerge
{
    /// <summary>The most items (separators and submenu items included) a plugin may add.</summary>
    public const int MaxItems = 40;

    /// <summary>A plugin's items may have one level of submenu, no deeper.</summary>
    public const int MaxDepth = 2;

    public const int MaxIdLength = 64;
    public const int MaxLabelLength = 80;

    /// <summary>
    /// Checks a plugin's items against the rules. Returns every problem found, in plain words, or an empty
    /// list when they are fine. <paramref name="defaults"/> is GlassLedge's default menu: a plugin can't reuse
    /// one of its ids, so <c>invokeMenuItem</c> and click events always mean one thing.
    /// </summary>
    public static IReadOnlyList<string> Validate(IReadOnlyList<WidgetMenuItem> items, IReadOnlyList<WidgetMenuItem> defaults)
    {
        ArgumentNullException.ThrowIfNull(items);
        ArgumentNullException.ThrowIfNull(defaults);

        var errors = new List<string>();
        var reserved = defaults.SelectMany(item => item.SelfAndDescendants())
            .Where(item => !item.IsSeparator)
            .Select(item => item.Id)
            .ToHashSet(StringComparer.Ordinal);
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var count = 0;

        void Check(IReadOnlyList<WidgetMenuItem> level, int depth)
        {
            foreach (var item in level)
            {
                count++;
                if (item.IsSeparator)
                {
                    if (item.Children is { Count: > 0 })
                    {
                        errors.Add("A separator can't have a submenu.");
                    }

                    continue;
                }

                if (string.IsNullOrWhiteSpace(item.Id))
                {
                    errors.Add("Every menu item needs an id.");
                }
                else if (item.Id.Length > MaxIdLength)
                {
                    errors.Add($"The menu item id \"{item.Id[..20]}…\" is longer than {MaxIdLength} characters.");
                }
                else if (item.Id == WidgetMenuItem.SeparatorId)
                {
                    errors.Add($"\"{WidgetMenuItem.SeparatorId}\" is kept for separators; give the item another id.");
                }
                else if (reserved.Contains(item.Id))
                {
                    errors.Add($"\"{item.Id}\" is one of GlassLedge's own menu ids; give the item another id.");
                }
                else if (!seen.Add(item.Id))
                {
                    errors.Add($"The menu item id \"{item.Id}\" is used more than once.");
                }

                if (string.IsNullOrWhiteSpace(item.Label))
                {
                    errors.Add($"The menu item \"{item.Id}\" needs a label.");
                }
                else if (item.Label.Length > MaxLabelLength)
                {
                    errors.Add($"The label of \"{item.Id}\" is longer than {MaxLabelLength} characters.");
                }

                if (item.Children is { Count: > 0 } children)
                {
                    if (depth >= MaxDepth)
                    {
                        errors.Add($"\"{item.Id}\" is a submenu inside a submenu; plugin menus can only go {MaxDepth} levels deep.");
                    }
                    else
                    {
                        Check(children, depth + 1);
                    }
                }
            }
        }

        Check(items, 1);
        if (count > MaxItems)
        {
            errors.Add($"A plugin can add at most {MaxItems} menu items; this menu has {count}.");
        }

        return errors;
    }

    /// <summary>
    /// The menu the person sees: the plugin's items first, then (when <paramref name="includeDefault"/> is true)
    /// a separator and GlassLedge's default menu. Every plugin item is marked <see cref="MenuItemSource.Plugin"/>.
    /// Call <see cref="Validate"/> first; this method assumes the items are valid.
    /// </summary>
    public static IReadOnlyList<WidgetMenuItem> Merge(
        IReadOnlyList<WidgetMenuItem> pluginItems,
        IReadOnlyList<WidgetMenuItem> defaults,
        bool includeDefault)
    {
        ArgumentNullException.ThrowIfNull(pluginItems);
        ArgumentNullException.ThrowIfNull(defaults);

        var merged = pluginItems.Select(MarkAsPlugin).ToList();
        if (!includeDefault)
        {
            return merged;
        }

        if (merged.Count > 0 && defaults.Count > 0)
        {
            merged.Add(WidgetMenuItem.Separator());
        }

        merged.AddRange(defaults);
        return merged;
    }

    /// <summary>Finds an item by id anywhere in the menu, or null.</summary>
    public static WidgetMenuItem? Find(IReadOnlyList<WidgetMenuItem> menu, string id) =>
        menu.SelectMany(item => item.SelfAndDescendants())
            .FirstOrDefault(item => !item.IsSeparator && item.Id == id);

    private static WidgetMenuItem MarkAsPlugin(WidgetMenuItem item) => item with
    {
        Source = MenuItemSource.Plugin,
        Children = item.Children?.Select(MarkAsPlugin).ToList(),
    };
}
