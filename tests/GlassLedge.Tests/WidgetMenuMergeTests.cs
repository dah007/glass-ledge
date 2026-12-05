using GlassLedge.Core.Models;
using GlassLedge.Core.Services;

namespace GlassLedge.Tests;

public sealed class WidgetMenuMergeTests
{
    private static readonly IReadOnlyList<WidgetMenuItem> Defaults =
    [
        new("color", "Color…"),
        new("layer", "Layer", Children: [new("layer.toFront", "Bring to front")]),
        WidgetMenuItem.Separator(),
        new("exit", "Exit"),
    ];

    [Fact]
    public void Merge_PutsThePluginsItemsFirst_ThenASeparator_ThenTheDefaults()
    {
        var merged = WidgetMenuMerge.Merge([new("refresh", "Refresh now")], Defaults, includeDefault: true);

        Assert.Equal(["refresh", WidgetMenuItem.SeparatorId, "color", "layer", WidgetMenuItem.SeparatorId, "exit"], merged.Select(i => i.Id));
        Assert.Equal(MenuItemSource.Plugin, merged[0].Source);
        Assert.Equal(MenuItemSource.Default, merged[2].Source);
    }

    [Fact]
    public void Merge_WithoutDefaults_ShowsOnlyThePluginsItems()
    {
        var merged = WidgetMenuMerge.Merge([new("refresh", "Refresh now")], Defaults, includeDefault: false);

        Assert.Equal(["refresh"], merged.Select(i => i.Id));
    }

    [Fact]
    public void Merge_WithNoPluginItems_IsJustTheDefaults_WithNoLeadingSeparator()
    {
        var merged = WidgetMenuMerge.Merge([], Defaults, includeDefault: true);

        Assert.Equal(Defaults.Select(i => i.Id), merged.Select(i => i.Id));
    }

    [Fact]
    public void Merge_MarksEveryPluginItemInASubmenuAsThePlugins()
    {
        var merged = WidgetMenuMerge.Merge(
            [new("units", "Units", Children: [new("units.c", "Celsius"), new("units.f", "Fahrenheit")])],
            Defaults,
            includeDefault: false);

        Assert.All(merged[0].SelfAndDescendants(), item => Assert.Equal(MenuItemSource.Plugin, item.Source));
    }

    [Fact]
    public void Validate_AcceptsAReasonableMenu()
    {
        IReadOnlyList<WidgetMenuItem> items =
        [
            new("refresh", "Refresh now"),
            WidgetMenuItem.Separator(MenuItemSource.Plugin),
            new("units", "Units", Children: [new("units.c", "Celsius", Checked: true)]),
        ];

        Assert.Empty(WidgetMenuMerge.Validate(items, Defaults));
    }

    [Theory]
    [InlineData("color")]
    [InlineData("layer.toFront")]
    [InlineData("exit")]
    public void Validate_RefusesAnIdGlassLedgeAlreadyUses(string id)
    {
        var errors = WidgetMenuMerge.Validate([new(id, "Mine")], Defaults);

        Assert.Contains(errors, error => error.Contains($"\"{id}\"") && error.Contains("GlassLedge"));
    }

    [Fact]
    public void Validate_RefusesDuplicateIdsAnywhereInTheTree()
    {
        var errors = WidgetMenuMerge.Validate(
            [new("a", "A"), new("sub", "Sub", Children: [new("a", "Also A")])],
            Defaults);

        Assert.Contains(errors, error => error.Contains("more than once"));
    }

    [Fact]
    public void Validate_RefusesASubmenuInsideASubmenu()
    {
        var errors = WidgetMenuMerge.Validate(
            [new("one", "One", Children: [new("two", "Two", Children: [new("three", "Three")])])],
            Defaults);

        Assert.Contains(errors, error => error.Contains("\"two\""));
    }

    [Fact]
    public void Validate_RefusesMissingIdsAndLabels()
    {
        var errors = WidgetMenuMerge.Validate([new("", "No id"), new("nolabel", " ")], Defaults);

        Assert.Contains(errors, error => error.Contains("needs an id"));
        Assert.Contains(errors, error => error.Contains("\"nolabel\" needs a label"));
    }

    [Fact]
    public void Validate_RefusesTooManyItems()
    {
        var items = Enumerable.Range(0, WidgetMenuMerge.MaxItems + 1)
            .Select(i => new WidgetMenuItem($"item{i}", $"Item {i}"))
            .ToList();

        Assert.Contains(WidgetMenuMerge.Validate(items, Defaults), error => error.Contains("at most"));
    }

    [Fact]
    public void Find_LooksInsideSubmenus_AndNeverReturnsASeparator()
    {
        Assert.Equal("Bring to front", WidgetMenuMerge.Find(Defaults, "layer.toFront")?.Label);
        Assert.Null(WidgetMenuMerge.Find(Defaults, WidgetMenuItem.SeparatorId));
    }
}
