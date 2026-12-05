using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Interop;
using GlassLedge.App.Interop;
using GlassLedge.Core.Models;

namespace GlassLedge.App;

/// <summary>
/// A plugin widget's right-click menu. GlassLedge's own items are described as data
/// (<see cref="WidgetMenuItem"/>), so the same list answers the API's <c>menu</c>, is merged with the plugin's
/// items by <c>mergeMenu</c>, and becomes the WPF menu the person sees. Each default item has a fixed id that
/// <see cref="Invoke"/> (and the API's <c>invokeMenuItem</c>) runs.
/// </summary>
internal static class PluginWidgetMenu
{
    internal const string Color = "color";
    internal const string Glossy = "glossy";
    internal const string Size = "size";
    internal const string Layer = "layer";
    internal const string Remove = "remove";
    internal const string AddWidget = "addWidget";
    internal const string AddPluginWidget = "addPluginWidget";
    internal const string TurnOnPlugins = "addPluginWidget.turnOnPlugins";
    internal const string Preferences = "preferences";
    internal const string About = "about";
    internal const string Exit = "exit";

    private const string SizePrefix = "size.";
    private const string AddPluginPrefix = "addPluginWidget.";

    private static readonly (string Id, string Label, LayerMove Move)[] LayerMoves =
    [
        ("layer.toFront", "Bring to front", LayerMove.ToFront),
        ("layer.forward", "Bring forward", LayerMove.Forward),
        ("layer.backward", "Send backward", LayerMove.Backward),
        ("layer.toBack", "Send to back", LayerMove.ToBack),
    ];

    private const string AlwaysOnTop = "layer.alwaysOnTop";

    private static readonly (WidgetSize Tier, string Label)[] SizeLabels =
    [
        (WidgetSize.Small, "Small"),
        (WidgetSize.Medium, "Medium"),
        (WidgetSize.Large, "Large"),
        (WidgetSize.ExtraLarge, "Extra large"),
    ];

    /// <summary>GlassLedge's own menu for the widget right now (what's checked and greyed out included).</summary>
    internal static IReadOnlyList<WidgetMenuItem> Defaults(PluginWidget widget, App app)
    {
        var items = new List<WidgetMenuItem>();

        // A card-less plugin has no glass to colour or gloss, in or out of High Contrast.
        if (widget.Manifest.Chrome != PluginChrome.None)
        {
            items.Add(new WidgetMenuItem(Color, "Color…"));
            items.Add(new WidgetMenuItem(Glossy, "Glossy", Checked: widget.Settings.GlossEnabled));
        }

        if (widget.SizeTier is { } current)
        {
            items.Add(new WidgetMenuItem(Size, "Size", Children: SizeLabels
                .Select(size => new WidgetMenuItem(SizeId(size.Tier), size.Label, Checked: size.Tier == current))
                .ToList()));
        }

        var layer = LayerMoves
            .Select(move => new WidgetMenuItem(move.Id, move.Label, Enabled: app.Layers.CanMove(widget, move.Move)))
            .Append(WidgetMenuItem.Separator())
            .Append(new WidgetMenuItem(AlwaysOnTop, "Always on top", Checked: widget.Settings.AlwaysOnTop,
                ToolTip: "Keep this widget above every window, including apps"))
            .ToList();
        items.Add(new WidgetMenuItem(Layer, "Layer", Children: layer));

        items.Add(WidgetMenuItem.Separator());
        items.Add(new WidgetMenuItem(Remove, "Remove widget"));
        items.Add(WidgetMenuItem.Separator());
        items.Add(new WidgetMenuItem(AddWidget, "Add widget…"));
        items.Add(new WidgetMenuItem(AddPluginWidget, "Add plugin widget", Children: AddPluginChildren(app)));
        items.Add(WidgetMenuItem.Separator());
        items.Add(new WidgetMenuItem(Preferences, "Preferences…"));
        items.Add(new WidgetMenuItem(About, "About"));
        items.Add(new WidgetMenuItem(Exit, "Exit"));
        return items;
    }

    /// <summary>
    /// Runs a default item by id, as if the person chose it. False for an id that isn't one of GlassLedge's, has
    /// children (a submenu does nothing itself), or is greyed out. Must be called on the UI thread.
    /// </summary>
    internal static bool Invoke(PluginWidget widget, App app, string id)
    {
        var item = Core.Services.WidgetMenuMerge.Find(Defaults(widget, app), id);
        if (item is null || !item.Enabled || item.Children is { Count: > 0 })
        {
            return false;
        }

        switch (id)
        {
            case Color: app.Plugins.ChooseColor(widget); return true;
            case Glossy: app.Plugins.ToggleGloss(widget); return true;
            case AlwaysOnTop: app.Layers.SetAlwaysOnTop(widget, !widget.Settings.AlwaysOnTop); return true;
            case Remove: app.Plugins.Remove(widget); return true;
            case AddWidget: app.AddWidget(); return true;
            case TurnOnPlugins: app.ShowPreferences(); return true;
            case Preferences: app.ShowPreferences(); return true;
            case About: app.ShowAbout(); return true;
            case Exit: Application.Current.Shutdown(); return true;
        }

        if (id.StartsWith(SizePrefix, StringComparison.Ordinal))
        {
            var size = SizeLabels.First(s => SizeId(s.Tier) == id).Tier;
            app.Plugins.SetSize(widget, size);
            return true;
        }

        if (LayerMoves.FirstOrDefault(move => move.Id == id) is { Id: not null } layerMove)
        {
            app.Layers.Move(widget, layerMove.Move);
            return true;
        }

        if (id.StartsWith(AddPluginPrefix, StringComparison.Ordinal))
        {
            app.Plugins.Add(id[AddPluginPrefix.Length..]);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Shows <paramref name="items"/> as a WPF menu at the mouse pointer. Choosing a default item runs it; choosing
    /// one of the plugin's calls <paramref name="onPluginItem"/> with its id.
    /// </summary>
    internal static void Show(IReadOnlyList<WidgetMenuItem> items, PluginWidget widget, App app, Action<string> onPluginItem)
    {
        var menu = new ContextMenu { Placement = PlacementMode.MousePoint };
        menu.SetResourceReference(Control.BackgroundProperty, BrandTheme.MenuBrushKey);
        menu.SetResourceReference(Control.BorderBrushProperty, BrandTheme.HairlineBrushKey);
        foreach (var item in items)
        {
            menu.Items.Add(ToControl(item, widget, app, onPluginItem));
        }

        // As with the tray menu: a menu opened without a window of ours in front only closes on an outside click
        // if it takes the foreground. The plugin allowed this (AllowSetForegroundWindow) before asking.
        menu.Opened += (_, _) =>
        {
            if (PresentationSource.FromVisual(menu) is HwndSource source)
            {
                NativeMethods.SetForegroundWindow(source.Handle);
            }
        };
        menu.Closed += (_, _) => app.Dispatcher.BeginInvoke(
            System.Windows.Threading.DispatcherPriority.Background, new Action(app.RestackWidgets));
        menu.IsOpen = true;
    }

    private static Control ToControl(WidgetMenuItem item, PluginWidget widget, App app, Action<string> onPluginItem)
    {
        if (item.IsSeparator)
        {
            return new Separator();
        }

        // Underscores mark access keys in WPF menu headers; double them so labels show as written.
        var control = new MenuItem
        {
            Header = item.Label.Replace("_", "__", StringComparison.Ordinal),
            IsEnabled = item.Enabled,
            ToolTip = item.ToolTip,
            IsCheckable = item.Checked is not null,
            IsChecked = item.Checked == true,
        };

        if (item.Children is { Count: > 0 } children)
        {
            foreach (var child in children)
            {
                control.Items.Add(ToControl(child, widget, app, onPluginItem));
            }

            return control;
        }

        var id = item.Id;
        control.Click += item.Source == MenuItemSource.Plugin
            ? (_, _) => onPluginItem(id)
            : (_, _) => Invoke(widget, app, id);
        return control;
    }

    private static string SizeId(WidgetSize size) =>
        SizePrefix + char.ToLowerInvariant(size.ToString()[0]) + size.ToString()[1..];

    private static List<WidgetMenuItem> AddPluginChildren(App app)
    {
        if (!app.Plugins.Enabled)
        {
            return [new WidgetMenuItem(TurnOnPlugins, "Turn on plugins in Preferences…")];
        }

        if (app.Plugins.Available.Count == 0)
        {
            return [new WidgetMenuItem(AddPluginPrefix + "none", "No plugins found", Enabled: false)];
        }

        return app.Plugins.Available
            .Select(plugin => new WidgetMenuItem(AddPluginPrefix + plugin.Manifest.Id, plugin.Manifest.Name, ToolTip: plugin.Manifest.Description))
            .ToList();
    }
}
