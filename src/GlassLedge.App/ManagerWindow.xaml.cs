using System.ComponentModel;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using GlassLedge.Core.Models;
using GlassLedge.Core.Services;
using Microsoft.Win32;

namespace GlassLedge.App;

/// <summary>The pages of the manager window's sidebar.</summary>
internal enum ManagerSection
{
    /// <summary>Every pane (what the code calls a widget), with the selected one's folder, name, size, colour and gloss.</summary>
    Panes,

    /// <summary>The app-wide switches that used to be Preferences.</summary>
    General,
}

/// <summary>
/// The GlassLedge manager: every pane in one list (panes are what the code calls widgets), with the selected
/// pane's folder, name, size, colour and gloss beside it, and the app-wide switches (what used to be Preferences) on the General page.
/// <para>
/// Everything applies at once, through the same code the widgets' own menus use, so there is no OK or Cancel.
/// The list follows changes made anywhere else too: it is rebuilt whenever the app saves its settings
/// (<see cref="App.SettingsSaved"/>). App keeps one instance; see <see cref="App.ShowManager"/>.
/// </para>
/// </summary>
internal sealed partial class ManagerWindow : Window
{
    private readonly App _app;

    /// <summary>True while the window is filling its controls, so their change events don't act.</summary>
    private bool _loading;

    /// <summary>True while the sidebar is being set from code, so its Checked events don't switch again.</summary>
    private bool _switchingSection;

    private List<ManagedWidget> _items = [];

    /// <summary>
    /// The folder widget whose name is in the name box. Kept apart from the list's selection, because the box
    /// loses focus (and saves) as the person clicks another widget, by which time the selection may have moved.
    /// </summary>
    private FolderWindow? _nameTarget;

    internal ManagerWindow(App app)
    {
        ArgumentNullException.ThrowIfNull(app);
        _app = app;

        // The brand brushes come from the app's resources (BrandTheme.Apply at startup and on every Windows
        // theme change), so this long-lived window follows light/dark without applying them itself.
        InitializeComponent();

        _app.SettingsSaved += App_SettingsSaved;
        Closed += (_, _) => _app.SettingsSaved -= App_SettingsSaved;

        LoadGeneral();
        RefreshWidgets(select: null);
        ShowSection(ManagerSection.Panes);
    }

    /// <summary>Switches to a page; a pane, if given, is selected on the Panes page.</summary>
    internal void Navigate(ManagerSection section, Window? widget)
    {
        if (widget is not null)
        {
            RefreshWidgets(widget);
            section = ManagerSection.Panes;
        }

        ShowSection(section);
    }

    // ---- Sidebar ----

    private void ShowSection(ManagerSection section)
    {
        _switchingSection = true;
        try
        {
            PanesNav.IsChecked = section == ManagerSection.Panes;
            GeneralNav.IsChecked = section == ManagerSection.General;
        }
        finally
        {
            _switchingSection = false;
        }

        PanesPage.Visibility = section == ManagerSection.Panes ? Visibility.Visible : Visibility.Collapsed;
        GeneralPage.Visibility = section == ManagerSection.General ? Visibility.Visible : Visibility.Collapsed;

        if (section == ManagerSection.General)
        {
            LoadGeneral(); // Start with Windows can change outside the app (Task Manager, Settings)
        }
    }

    private void Nav_Checked(object sender, RoutedEventArgs e)
    {
        // PanesNav starts checked in XAML, which raises this before the pages exist.
        if (_switchingSection || PanesPage is null || GeneralPage is null)
        {
            return;
        }

        ShowSection(ReferenceEquals(sender, GeneralNav) ? ManagerSection.General : ManagerSection.Panes);
    }

    private void About_Click(object sender, RoutedEventArgs e) => _app.ShowAbout();

    // ---- Panes page: the list ----

    private ManagedWidget? Selected => WidgetList.SelectedItem as ManagedWidget;

    private void App_SettingsSaved(object? sender, EventArgs e) => RefreshWidgets(select: null);

    /// <summary>
    /// Brings the list up to date with the app's widgets. When the same widgets are there in the same order the
    /// rows are updated in place, so keyboard focus and scrolling stay put; otherwise the list is rebuilt. The
    /// given widget is selected, else the one that was, else the first.
    /// </summary>
    private void RefreshWidgets(Window? select)
    {
        var folders = _app.Widgets;
        var plugins = _app.Plugins.Windows;
        var folderLabels = WidgetName.MenuLabels(folders.Select(widget => widget.Settings).ToList());
        var pluginLabels = _app.Plugins.MenuLabels();

        var rows = new List<(Window Window, string Name, string Detail)>();
        for (var i = 0; i < folders.Count; i++)
        {
            rows.Add((folders[i], folderLabels[i], WidgetSummary.Describe(folders[i].Settings)));
        }

        for (var i = 0; i < plugins.Count; i++)
        {
            var plugin = plugins[i];
            var name = i < pluginLabels.Count ? pluginLabels[i] : plugin.Manifest.Name;
            WidgetSize? size = plugin.HasSizes ? plugin.Settings.Size ?? WidgetSize.Medium : null;
            rows.Add((plugin, name, WidgetSummary.DescribePlugin(plugin.Manifest.Name, size)));
        }

        var keep = select ?? Selected?.Window;

        _loading = true;
        try
        {
            if (_items.Count == rows.Count && _items.Select(item => item.Window).SequenceEqual(rows.Select(row => row.Window)))
            {
                for (var i = 0; i < rows.Count; i++)
                {
                    _items[i].Update(rows[i].Name, rows[i].Detail);
                }
            }
            else
            {
                _items = rows.Select(row => ManagedWidget.For(row.Window, row.Name, row.Detail)).ToList();
                WidgetList.ItemsSource = _items;
            }

            var target = _items.FirstOrDefault(item => ReferenceEquals(item.Window, keep)) ?? _items.FirstOrDefault();
            if (!ReferenceEquals(WidgetList.SelectedItem, target))
            {
                WidgetList.SelectedItem = target;
            }
        }
        finally
        {
            _loading = false;
        }

        if (Selected is { } selected)
        {
            WidgetList.ScrollIntoView(selected);
        }

        EmptyListText.Visibility = _items.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
        CountText.Text = WidgetSummary.CountLine(folders.Count, plugins.Count, _app.WidgetsHidden);
        HideAllButton.Content = _app.WidgetsHidden ? "Show all" : "Hide all";
        HideAllButton.IsEnabled = _items.Count > 0;
        ShowDetail(Selected);
    }

    private void WidgetList_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (!_loading)
        {
            ShowDetail(Selected);
        }
    }

    /// <summary>
    /// Opens the same "Add pane" menu as the tray and the panes' own menus, under the button. A pane added from
    /// it saves the settings, which refreshes the list (<see cref="App_SettingsSaved"/>).
    /// </summary>
    private void AddPane_Click(object sender, RoutedEventArgs e)
    {
        var menu = new ContextMenu
        {
            PlacementTarget = AddPaneButton,
            Placement = PlacementMode.Bottom,
        };
        menu.SetResourceReference(Control.BackgroundProperty, BrandTheme.MenuBrushKey);
        PluginMenu.Fill(menu, _app);
        menu.IsOpen = true;
    }

    private void HideAll_Click(object sender, RoutedEventArgs e)
    {
        _app.ToggleWidgetsHidden();
        RefreshWidgets(select: null);
    }

    // ---- Panes page: the selected pane ----

    /// <summary>Fills the detail panel for a widget: every row the widget has, hiding the ones it doesn't.</summary>
    private void ShowDetail(ManagedWidget? item)
    {
        DetailPanel.Visibility = item is null ? Visibility.Collapsed : Visibility.Visible;
        NoSelectionText.Visibility = item is null && _items.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
        if (item is null)
        {
            _nameTarget = null;
            return;
        }

        var folder = item.Folder;
        var plugin = item.Plugin;
        var isFolder = folder is not null;

        _loading = true;
        try
        {
            DetailTitle.Text = item.Name;

            FolderRow.Visibility = isFolder ? Visibility.Visible : Visibility.Collapsed;
            NameRow.Visibility = isFolder ? Visibility.Visible : Visibility.Collapsed;
            if (folder is not null)
            {
                FolderPathText.Text = folder.Settings.FolderPath;

                // Don't overwrite what someone is typing when a save elsewhere refreshes the panel.
                if (!ReferenceEquals(_nameTarget, folder) || !NameBox.IsKeyboardFocusWithin)
                {
                    NameBox.Text = folder.Settings.CustomName ?? string.Empty;
                }
            }

            _nameTarget = folder;

            WidgetSize? size = null;
            if (folder is not null)
            {
                size = folder.Settings.Size;
            }
            else if (plugin is { HasSizes: true })
            {
                size = plugin.Settings.Size ?? WidgetSize.Medium;
            }

            SizeRow.Visibility = size is null ? Visibility.Collapsed : Visibility.Visible;
            if (size is { } chosen)
            {
                SizeSmall.IsChecked = chosen == WidgetSize.Small;
                SizeMedium.IsChecked = chosen == WidgetSize.Medium;
                SizeLarge.IsChecked = chosen == WidgetSize.Large;
                SizeExtraLarge.IsChecked = chosen == WidgetSize.ExtraLarge;
            }

            // A chrome:none plugin has no glass, so colour and gloss do nothing for it.
            var hasGlass = isFolder || plugin is { HasGlass: true };
            var color = folder?.Settings.BackgroundColor ?? plugin?.Settings.BackgroundColor;
            ColorRow.Visibility = hasGlass ? Visibility.Visible : Visibility.Collapsed;
            ColorText.Text = WidgetSummary.DescribeColor(color);
            if (ColorMath.TryParseHex(color, out var argb, out _))
            {
                ColorSwatch.Background = WidgetTheme.ToBrush(argb);
                ResetColorButton.IsEnabled = true;
            }
            else
            {
                ColorSwatch.SetResourceReference(Border.BackgroundProperty, WidgetTheme.TintBrushKey);
                ResetColorButton.IsEnabled = false;
            }

            GlossSwitch.Visibility = hasGlass ? Visibility.Visible : Visibility.Collapsed;
            GlossSwitch.IsChecked = folder?.Settings.GlossEnabled ?? plugin?.Settings.GlossEnabled ?? true;
            CollapseSwitch.Visibility = isFolder ? Visibility.Visible : Visibility.Collapsed;
            CollapseSwitch.IsChecked = folder?.Settings.IsCollapsed == true;
            CollapseDivider.Visibility = hasGlass && isFolder ? Visibility.Visible : Visibility.Collapsed;
            SwitchCard.Visibility = hasGlass || isFolder ? Visibility.Visible : Visibility.Collapsed;
        }
        finally
        {
            _loading = false;
        }
    }

    private void ChangeFolder_Click(object sender, RoutedEventArgs e) => Selected?.Folder?.ChangeFolder();

    private void NameBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            CommitName();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape && _nameTarget is { } folder)
        {
            NameBox.Text = folder.Settings.CustomName ?? string.Empty;
            NameBox.SelectAll();
            e.Handled = true;
        }
    }

    private void NameBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e) => CommitName();

    /// <summary>Saves the typed name to the widget it belongs to, unless nothing changed.</summary>
    private void CommitName()
    {
        if (_loading || _nameTarget is not { } folder)
        {
            return;
        }

        var name = WidgetName.NormalizeCustomName(NameBox.Text, folder.Settings.FolderPath);
        if (!string.Equals(name, folder.Settings.CustomName, StringComparison.Ordinal))
        {
            folder.SetName(NameBox.Text);
        }
    }

    private void Size_Checked(object sender, RoutedEventArgs e)
    {
        if (_loading || sender is not RadioButton { Tag: string tag } || !Enum.TryParse<WidgetSize>(tag, out var size))
        {
            return;
        }

        if (Selected?.Folder is { } folder && folder.Settings.Size != size)
        {
            folder.SetSize(size);
        }
        else if (Selected?.Plugin is { } plugin && plugin.Settings.Size != size)
        {
            plugin.SetSize(size);
        }
    }

    private void ChooseColor_Click(object sender, RoutedEventArgs e)
    {
        Selected?.Folder?.ChooseColor();
        Selected?.Plugin?.ChooseColor();
    }

    private void ResetColor_Click(object sender, RoutedEventArgs e)
    {
        Selected?.Folder?.ResetColor();
        Selected?.Plugin?.ResetColor();
    }

    private void Gloss_Click(object sender, RoutedEventArgs e)
    {
        var enabled = GlossSwitch.IsChecked == true;
        Selected?.Folder?.SetGloss(enabled);
        Selected?.Plugin?.SetGloss(enabled);
    }

    private void Collapse_Click(object sender, RoutedEventArgs e) =>
        Selected?.Folder?.SetCollapsed(CollapseSwitch.IsChecked == true);

    private void ShowOnDesktop_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } item)
        {
            return;
        }

        // Moving focus to a hidden widget would show nothing, so bring them all back first.
        if (_app.WidgetsHidden)
        {
            _app.ShowAllWidgets();
        }

        item.Folder?.FocusFromKeyboard();
        item.Plugin?.FocusFromKeyboard();
    }

    private void Remove_Click(object sender, RoutedEventArgs e)
    {
        if (Selected is not { } item)
        {
            return;
        }

        if (item.Folder is { } folder)
        {
            _app.ConfirmAndRemoveWidget(folder); // asks first; the folder itself isn't touched
            return;
        }

        if (item.Plugin is { } plugin)
        {
            var answer = MessageBox.Show(
                this,
                $"Remove the \"{item.Name}\" pane?",
                "Remove pane",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (answer == MessageBoxResult.Yes)
            {
                _app.Plugins.Remove(plugin);
            }
        }
    }

    // ---- General page ----

    private void LoadGeneral()
    {
        var packaged = StartupRegistration.IsPackaged;
        StartSwitch.IsChecked = !packaged && StartupRegistration.IsEnabled();
        if (packaged)
        {
            // The Store build can't write the Run entry; Windows owns the switch.
            StartSwitch.IsEnabled = false;
            StartDetail.Text = "Managed by Windows. Open Settings > Apps > Startup to change it.";
        }

        PaneSwitch.IsChecked = _app.OpenFoldersInPane;
        PluginsSwitch.IsChecked = _app.Settings.AllowPlugins;
        WarnBeforeInstallSwitch.IsChecked = _app.Settings.WarnBeforePluginInstall;

        _loading = true;
        try
        {
            RoundnessSlider.Value = _app.Settings.PaneCornerRadius;
            RoundnessBox.Text = FormatRoundness(_app.Settings.PaneCornerRadius);
        }
        finally
        {
            _loading = false;
        }
    }

    private void StartSwitch_Click(object sender, RoutedEventArgs e)
    {
        var wanted = StartSwitch.IsChecked == true;
        if (StartupRegistration.TrySet(wanted))
        {
            return;
        }

        StartSwitch.IsChecked = !wanted;
        MessageBox.Show(
            this,
            "Windows wouldn't let GlassLedge change its startup setting.",
            "GlassLedge",
            MessageBoxButton.OK,
            MessageBoxImage.Warning);
    }

    private void PaneSwitch_Click(object sender, RoutedEventArgs e) =>
        _app.SetOpenFoldersInPane(PaneSwitch.IsChecked == true);

    private void PluginsSwitch_Click(object sender, RoutedEventArgs e)
    {
        _app.SetAllowPlugins(PluginsSwitch.IsChecked == true);

        // Turning plugins on or off adds or closes plugin widgets after the settings were saved.
        RefreshWidgets(select: null);
    }

    /// <summary>
    /// Re-reads the plugins folder for plugins that were copied in by hand, outside the installer flow
    /// below. Picks up new or removed plugins with no restart. Anything skipped (a typo in plugin.json,
    /// a missing entry file, and so on) is reported, since there's otherwise no other sign that it happened.
    /// </summary>
    private void RescanPluginsButton_Click(object sender, RoutedEventArgs e)
    {
        _app.Plugins.Rescan();
        RefreshWidgets(select: null);

        var problems = _app.Plugins.Problems;
        if (problems.Count > 0)
        {
            var message = string.Join("\n", problems.Select(p => $"{Path.GetFileName(p.Folder)}: {p.Message}"));
            MessageBox.Show(this, message, "Some plugins couldn't be loaded", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    /// <summary>General > Plugins > Warn before installing a plugin. Reversible: see the install flow below.</summary>
    private void WarnBeforeInstallSwitch_Click(object sender, RoutedEventArgs e)
    {
        _app.Settings.WarnBeforePluginInstall = WarnBeforeInstallSwitch.IsChecked == true;
        _app.SaveSettings();
    }

    /// <summary>
    /// Lets the user pick a plugin .zip, extracts it to staging, and either promotes it straight away
    /// (first install of this plugin id) or, if a version is already installed, asks before replacing it.
    /// Replacing an installed plugin needs a restart, since its assembly is already loaded; a fresh
    /// install does not.
    /// </summary>
    private void InstallPluginButton_Click(object sender, RoutedEventArgs e)
    {
        var dialog = new OpenFileDialog { Title = "Install plugin", Filter = "Plugin package (*.zip)|*.zip" };
        if (dialog.ShowDialog(this) != true)
        {
            return;
        }

        if (_app.Settings.WarnBeforePluginInstall)
        {
            var warning = new PluginInstallWarningWindow { Owner = this };
            if (warning.ShowDialog() != true)
            {
                return;
            }

            if (warning.SuppressFutureWarnings)
            {
                _app.Settings.WarnBeforePluginInstall = false;
                _app.SaveSettings();
            }
        }

        var pluginsRoot = SettingsPaths.GetUserPluginsFolder();
        var result = PluginZipInstaller.ExtractToStaging(dialog.FileName, pluginsRoot);
        if (!result.IsValid)
        {
            MessageBox.Show(this, string.Join("\n", result.Errors), "Couldn't install plugin",
                MessageBoxButton.OK, MessageBoxImage.Error);
            return;
        }

        var manifest = result.Manifest!;
        try
        {
            var productionFolder = Path.Combine(pluginsRoot, manifest.Id);
            if (!Directory.Exists(productionFolder))
            {
                PluginZipInstaller.Promote(pluginsRoot, manifest.Id);
                _app.Plugins.Rescan();
                RefreshWidgets(select: null);
                MessageBox.Show(this, $"\"{manifest.Name}\" is installed and ready to add.", "Plugin installed",
                    MessageBoxButton.OK, MessageBoxImage.Information);
                return;
            }

            var existing = _app.Plugins.Available.FirstOrDefault(p =>
                string.Equals(p.Manifest.Id, manifest.Id, StringComparison.OrdinalIgnoreCase));
            var existingVersion = existing?.Manifest.Version ?? "unknown";
            var answer = MessageBox.Show(
                this,
                $"\"{manifest.Name}\" is already installed (version {existingVersion}). Replace it with version {manifest.Version}?",
                "Replace plugin",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (answer != MessageBoxResult.Yes)
            {
                PluginZipInstaller.CancelStaged(pluginsRoot, manifest.Id);
                return;
            }

            MessageBox.Show(this, "GlassLedge needs to restart to finish installing this update.", "Restart required",
                MessageBoxButton.OK, MessageBoxImage.Information);

            if (!_app.RestartToApplyPluginUpdate())
            {
                // The staged update under .staging\<id> is untouched; a future launch (restarted by hand,
                // or just the next sign-in) will pick it up via PluginZipInstaller.ApplyPending.
                MessageBox.Show(
                    this,
                    "GlassLedge couldn't restart itself, but the update is saved — it will be applied the next time you start GlassLedge normally.",
                    "Couldn't restart",
                    MessageBoxButton.OK,
                    MessageBoxImage.Warning);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            try
            {
                PluginZipInstaller.CancelStaged(pluginsRoot, manifest.Id);
            }
            catch (Exception cleanupEx) when (cleanupEx is IOException or UnauthorizedAccessException)
            {
                // Best effort: we're already in an error path and don't want a second exception to escape.
            }

            MessageBox.Show(this, ex.Message, "Couldn't install plugin", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void RoundnessSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_loading)
        {
            return;
        }

        SetRoundness(e.NewValue);
    }

    private void RoundnessBox_PreviewTextInput(object sender, TextCompositionEventArgs e) =>
        e.Handled = !e.Text.All(char.IsAsciiDigit);

    private void RoundnessBox_KeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter)
        {
            CommitRoundness();
            e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            RoundnessBox.Text = FormatRoundness(_app.Settings.PaneCornerRadius);
            RoundnessBox.SelectAll();
            e.Handled = true;
        }
    }

    private void RoundnessBox_LostKeyboardFocus(object sender, KeyboardFocusChangedEventArgs e) => CommitRoundness();

    private void CommitRoundness()
    {
        if (_loading)
        {
            return;
        }

        if (PaneRoundness.TryParse(RoundnessBox.Text, out var value))
        {
            SetRoundness(value);
        }
        else
        {
            RoundnessBox.Text = FormatRoundness(_app.Settings.PaneCornerRadius);
        }
    }

    private void SetRoundness(double value)
    {
        var clamped = PaneRoundness.Clamp(value);

        _loading = true;
        try
        {
            RoundnessSlider.Value = clamped;
            RoundnessBox.Text = FormatRoundness(clamped);
        }
        finally
        {
            _loading = false;
        }

        _app.SetPaneCornerRadius(clamped);
    }

    private static string FormatRoundness(double value) => value.ToString("0", CultureInfo.InvariantCulture);
}

/// <summary>
/// One row of the manager's widget list: a folder widget or a plugin widget, and the name and line of detail
/// the row shows. The row updates in place (see <see cref="Update"/>) so the list doesn't lose its place.
/// </summary>
internal sealed class ManagedWidget : INotifyPropertyChanged
{
    private static readonly Geometry FolderIcon = Frozen(Geometry.Parse(
        "M3,7 A2,2 0 0 1 5,5 L9.5,5 L11.5,7 L19,7 A2,2 0 0 1 21,9 L21,17 A2,2 0 0 1 19,19 L5,19 A2,2 0 0 1 3,17 Z"));

    private static readonly Geometry PluginIcon = Frozen(Geometry.Parse(
        "M9,3 L9,8 M15,3 L15,8 M7,8 L17,8 L17,11 A5,5 0 0 1 7,11 Z M12,16 L12,21"));

    private ManagedWidget(Window window, string name, string detail)
    {
        Window = window;
        Folder = window as FolderWindow;
        Plugin = window as PluginWidgetWindow;
        Name = name;
        Detail = detail;
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    /// <summary>The widget's window; the same window keeps the same row across refreshes.</summary>
    internal Window Window { get; }

    internal FolderWindow? Folder { get; }

    internal PluginWidgetWindow? Plugin { get; }

    public Geometry Icon => Folder is not null ? FolderIcon : PluginIcon;

    public string Name { get; private set; }

    public string Detail { get; private set; }

    internal static ManagedWidget For(Window window, string name, string detail) => new(window, name, detail);

    internal void Update(string name, string detail)
    {
        if (!string.Equals(Name, name, StringComparison.Ordinal))
        {
            Name = name;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Name)));
        }

        if (!string.Equals(Detail, detail, StringComparison.Ordinal))
        {
            Detail = detail;
            PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(Detail)));
        }
    }

    private static Geometry Frozen(Geometry geometry)
    {
        geometry.Freeze();
        return geometry;
    }
}
