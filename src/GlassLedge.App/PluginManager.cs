using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Threading;
using GlassLedge.App.Api;
using GlassLedge.App.Interop;
using GlassLedge.Core.Models;
using GlassLedge.Core.Services;

namespace GlassLedge.App;

/// <summary>
/// Knows which plugins exist and runs their widgets. Each plugin widget is its own program, started by GlassLedge
/// with a token, which talks back over the GraphQL plugin API (<see cref="PluginApiServer"/>). Finding plugins
/// only reads <c>plugin.json</c> files; no plugin program starts until <see cref="Enabled"/>.
/// <para>
/// This is also the app side of the API (<see cref="IPluginApiHost"/>): requests arrive on the server's threads
/// and each is moved onto the UI thread here, where every widget and setting lives.
/// </para>
/// </summary>
internal sealed class PluginManager(App app) : IPluginApiHost
{
    private const double NewWidgetOffset = 100;
    private const double NewWidgetCascade = 30;

    /// <summary>How long a plugin's program has to register its window before GlassLedge gives up on it.</summary>
    private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(20);

    /// <summary>How long a program has to exit after a CLOSING event before it is stopped.</summary>
    private static readonly TimeSpan CloseTimeout = TimeSpan.FromSeconds(2);

    private readonly List<PluginWidget> _widgets = [];
    private readonly PluginSessions _sessions = new();
    private readonly HashSet<string> _runtimeNotices = [];
    private PluginDiscoveryResult _discovery = new([], []);
    private Task<PluginApiServer>? _server;

    /// <summary>True while Allow plugins is on and plugin programs may run.</summary>
    internal bool Enabled { get; private set; }

    /// <summary>The running plugin widgets, in the order they were started.</summary>
    internal IReadOnlyList<PluginWidget> Widgets => _widgets;

    /// <summary>The valid plugins found on disk, whether or not plugins are enabled.</summary>
    internal IReadOnlyList<DiscoveredPlugin> Available => _discovery.Plugins;

    /// <summary>Plugin folders that were skipped, and why (a bad plugin.json, a missing .exe, and so on).</summary>
    internal IReadOnlyList<PluginProblem> Problems => _discovery.Problems;

    /// <summary>The folders searched, in priority order: shipped with the app first, then the person's own.</summary>
    internal static IReadOnlyList<string> SearchFolders { get; } =
    [
        SettingsPaths.GetInstalledPluginsFolder(AppContext.BaseDirectory),
        SettingsPaths.GetUserPluginsFolder(),
    ];

    // ---- Turning plugins on and off ----

    /// <summary>Called once at startup, after the folder widgets exist.</summary>
    internal void Start(bool allowPlugins)
    {
        _discovery = PluginDiscovery.Find(SearchFolders);
        if (allowPlugins)
        {
            Enable();
        }
    }

    /// <summary>Applies a change to Preferences > Allow plugins straight away, with no restart.</summary>
    internal void SetEnabled(bool allowPlugins)
    {
        if (allowPlugins == Enabled)
        {
            return;
        }

        if (allowPlugins)
        {
            _discovery = PluginDiscovery.Find(SearchFolders); // pick up plugins dropped in since startup
            Enable();
        }
        else
        {
            Enabled = false;
            foreach (var widget in _widgets.ToList())
            {
                Stop(widget);
            }

            _widgets.Clear();
        }
    }

    private void Enable()
    {
        Enabled = true;
        _server ??= PluginApiServer.StartAsync(this, _sessions);

        // Bring back the widgets that were saved. A plugin that is gone keeps its settings (it may return).
        foreach (var saved in app.Settings.PluginWidgets.ToList())
        {
            _ = LaunchAsync(saved, isNew: false);
        }
    }

    /// <summary>Stops every plugin program and the API server. Called once, as GlassLedge exits.</summary>
    internal void Shutdown()
    {
        Enabled = false;
        var running = _widgets.ToList();
        _widgets.Clear();
        foreach (var widget in running)
        {
            widget.Stopping = true;
            Publish(widget, new WidgetEvent(WidgetEventKind.Closing));
        }

        // Give the programs a moment to exit by themselves, then stop the rest.
        var deadline = DateTime.UtcNow + TimeSpan.FromSeconds(1.5);
        foreach (var widget in running)
        {
            var left = deadline - DateTime.UtcNow;
            if (widget.Process is { } process && !process.WaitForExit(left > TimeSpan.Zero ? left : TimeSpan.Zero))
            {
                Kill(process);
            }
        }

        if (_server is { IsCompletedSuccessfully: true } server)
        {
            server.Result.DisposeAsync().AsTask().Wait(TimeSpan.FromSeconds(2));
        }
    }

    // ---- Adding, starting and stopping widgets ----

    /// <summary>Adds a new widget for a plugin, cascaded like a new folder widget.</summary>
    internal void Add(string pluginId)
    {
        if (!Enabled)
        {
            return;
        }

        // A new widget added while the others are hidden would be invisible; bring them all back.
        if (app.WidgetsHidden)
        {
            app.ShowAllWidgets();
        }

        var cascade = NewWidgetCascade * (app.Settings.Windows.Count + app.Settings.PluginWidgets.Count);
        var saved = new PluginWidgetSettings
        {
            PluginId = pluginId,
            Left = NewWidgetOffset + cascade,
            Top = NewWidgetOffset + cascade,
        };

        _ = LaunchAsync(saved, isNew: true);
    }

    /// <summary>Removes a widget for good: from settings, and its program is closed.</summary>
    internal void Remove(PluginWidget widget)
    {
        app.Settings.PluginWidgets.Remove(widget.Settings);
        _widgets.Remove(widget);
        app.SaveSettings();
        Stop(widget);
    }

    private async Task LaunchAsync(PluginWidgetSettings saved, bool isNew)
    {
        var plugin = Available.FirstOrDefault(found =>
            string.Equals(found.Manifest.Id, saved.PluginId, StringComparison.OrdinalIgnoreCase));
        if (plugin is null)
        {
            return;
        }

        PluginApiServer server;
        try
        {
            server = await _server!;
        }
        catch (Exception ex)
        {
            app.Notify($"Plugins can't run: GlassLedge couldn't start its plugin API ({ex.Message}).");
            return;
        }

        if (!Enabled)
        {
            return; // turned off while the server started
        }

        // A .NET plugin needs its runtime installed (none ship with GlassLedge). Say which one, rather than let
        // the program fail. A restored widget keeps its settings and starts next time once the runtime is there;
        // a new one isn't added, so trying again doesn't pile up widgets that can't start.
        var executable = Path.Combine(plugin.Folder, plugin.Manifest.Executable);
        if (DotNetRuntimes.FirstMissingFor(executable, DotNetInstall.Roots()) is { } missing)
        {
            NotifyMissingRuntime(plugin.Manifest.Name, missing);
            return;
        }

        var widget = new PluginWidget(saved, plugin);
        widget.KeepOnScreen();
        widget.Token = _sessions.Issue(new PluginCaller(plugin.Manifest.Id, saved.Id));

        var start = new ProcessStartInfo(executable)
        {
            UseShellExecute = false,
            WorkingDirectory = plugin.Folder,
            Environment =
            {
                ["GLASSLEDGE_API_URL"] = server.Endpoint.AbsoluteUri,
                ["GLASSLEDGE_TOKEN"] = widget.Token,
                ["GLASSLEDGE_WIDGET_ID"] = saved.Id.ToString(),
                ["GLASSLEDGE_PLUGIN_ID"] = plugin.Manifest.Id,
            },
        };

        try
        {
            var process = new Process { StartInfo = start, EnableRaisingEvents = true };
            process.Exited += (_, _) => app.Dispatcher.BeginInvoke(() => OnExited(widget));
            process.Start();
            widget.Process = process;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException)
        {
            _sessions.Revoke(widget.Token);
            app.Notify($"The \"{plugin.Manifest.Name}\" plugin couldn't start: {ex.Message}");
            return;
        }

        _widgets.Add(widget);
        if (isNew)
        {
            app.Settings.PluginWidgets.Add(saved);
            app.SaveSettings();
        }

        // A program that never opens its window is stopped, rather than left running unseen.
        var timer = new DispatcherTimer { Interval = StartTimeout };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            if (widget.Handle == IntPtr.Zero && !widget.Stopping && _widgets.Contains(widget))
            {
                app.Notify($"The \"{plugin.Manifest.Name}\" plugin didn't open its widget, so it was stopped.");
                _widgets.Remove(widget);
                Stop(widget);
            }
        };
        timer.Start();
    }

    /// <summary>Asks a widget's program to close, and stops it if it hasn't within <see cref="CloseTimeout"/>.</summary>
    private void Stop(PluginWidget widget)
    {
        widget.Stopping = true;
        Publish(widget, new WidgetEvent(WidgetEventKind.Closing));

        if (widget.Process is not { } process)
        {
            Forget(widget);
            return;
        }

        _ = Task.Run(async () =>
        {
            try
            {
                await process.WaitForExitAsync(new CancellationTokenSource(CloseTimeout).Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                Kill(process);
            }
        });
    }

    private void OnExited(PluginWidget widget)
    {
        var expected = widget.Stopping;
        var code = widget.Process?.ExitCode;
        Forget(widget);

        if (!expected && _widgets.Remove(widget))
        {
            // The widget keeps its settings, so it comes back the next time plugins start.
            if (code == DotNetRuntimes.FrameworkMissingExitCode)
            {
                // The check before starting found nothing missing (an unusual install the host searches differently),
                // but .NET still couldn't find a runtime. Point at the plugin's main one.
                var framework = new DotNetFramework("Microsoft.WindowsDesktop.App", new Version(Environment.Version.Major, 0, 0));
                NotifyMissingRuntime(widget.Manifest.Name, framework);
            }
            else
            {
                app.Notify($"The \"{widget.Manifest.Name}\" plugin stopped unexpectedly (exit code {code}).");
            }
        }
    }

    /// <summary>
    /// Tells the person a plugin needs a .NET runtime that isn't installed; clicking the notification downloads
    /// Microsoft's installer. Once per runtime per run of GlassLedge, so several widgets don't repeat it.
    /// </summary>
    private void NotifyMissingRuntime(string pluginName, DotNetFramework framework)
    {
        if (!_runtimeNotices.Add(framework.DisplayName))
        {
            return;
        }

        app.Notify(
            $"The \"{pluginName}\" plugin needs the {framework.DisplayName}, which isn't installed. Click here to download it from Microsoft, then turn plugins off and on again.",
            () => DotNetInstall.Download(framework));
    }

    private void Forget(PluginWidget widget)
    {
        if (widget.Token is { } token)
        {
            _sessions.Revoke(token);
            widget.Token = null;
        }

        widget.Handle = IntPtr.Zero;
    }

    private static void Kill(Process process)
    {
        try
        {
            process.Kill(entireProcessTree: true);
        }
        catch (Exception ex) when (ex is InvalidOperationException or Win32Exception)
        {
            // Already gone.
        }
    }

    // ---- What the app does to plugin widgets ----

    internal void HideAll()
    {
        foreach (var widget in _widgets)
        {
            Publish(widget, new WidgetEvent(WidgetEventKind.VisibilityChanged, Visible: false));
        }
    }

    internal void ShowAll()
    {
        foreach (var widget in _widgets)
        {
            Publish(widget, new WidgetEvent(WidgetEventKind.VisibilityChanged, Visible: true));
        }
    }

    /// <summary>Re-works out every widget's colours after the wallpaper or a Windows setting changed.</summary>
    internal void RefreshColors()
    {
        foreach (var widget in _widgets)
        {
            PublishTheme(widget);
        }
    }

    /// <summary>Moves keyboard focus into the widget (the tray's Go to widget).</summary>
    internal void Focus(PluginWidget widget)
    {
        if (app.WidgetsHidden)
        {
            app.ShowAllWidgets();
        }

        if (widget.Process is { } process)
        {
            NativeMethods.AllowSetForegroundWindow(process.Id);
        }

        Publish(widget, new WidgetEvent(WidgetEventKind.FocusRequested));
    }

    internal void ChooseColor(PluginWidget widget)
    {
        var picker = new ColorPickerWindow(widget.SavedColor);
        picker.ColorChanged += (_, _) =>
        {
            widget.PreviewColor = picker.SelectedColor;
            PublishTheme(widget); // live preview, drawn by the plugin's window
        };

        if (picker.ShowDialog() == true)
        {
            widget.Settings.BackgroundColor = picker.SelectedColor is { } argb ? ColorMath.ToArgbHex(argb) : null;
            app.SaveSettings();
        }

        widget.PreviewColor = null;
        PublishTheme(widget); // the saved choice, or back to it after Cancel
        app.RestackWidgets();
    }

    internal void ToggleGloss(PluginWidget widget)
    {
        widget.Settings.GlossEnabled = !widget.Settings.GlossEnabled;
        app.SaveSettings();
        PublishTheme(widget);
    }

    internal void SetSize(PluginWidget widget, WidgetSize size)
    {
        widget.Settings.Size = size;
        var moved = widget.KeepOnScreen(); // a bigger size may push it past the screen edge, as with folder widgets
        app.SaveSettings();
        Publish(widget, new WidgetEvent(WidgetEventKind.SizeChanged, Sizes: widget.Sizes));
        if (moved)
        {
            Publish(widget, new WidgetEvent(WidgetEventKind.PositionChanged, Position: widget.Position));
        }

        app.RestackWidgets();
    }

    /// <summary>Menu labels for the running plugin widgets: the plugin's name, numbered when there are several of one kind.</summary>
    internal IReadOnlyList<string> MenuLabels()
    {
        var totals = _widgets.GroupBy(widget => widget.Manifest.Id, StringComparer.OrdinalIgnoreCase)
            .ToDictionary(group => group.Key, group => group.Count(), StringComparer.OrdinalIgnoreCase);
        var seen = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);

        var labels = new List<string>();
        foreach (var widget in _widgets)
        {
            var id = widget.Manifest.Id;
            seen[id] = seen.GetValueOrDefault(id) + 1;
            labels.Add(totals[id] == 1 ? widget.Manifest.Name : $"{widget.Manifest.Name} {seen[id]}");
        }

        return labels;
    }

    // ---- Theme ----

    /// <summary>
    /// The widget's glass colours: the same rules as a folder widget's, except that a card-less (<c>chrome: "none"</c>)
    /// widget keeps white text, since it sits straight on the wallpaper. High Contrast wins over everything.
    /// </summary>
    internal ThemeInfo ThemeFor(PluginWidget widget)
    {
        var highContrast = SystemParameters.HighContrast;
        var card = widget.HasCard;
        var color = widget.PreviewColor ?? widget.SavedColor;

        WidgetPalette palette;
        if (!card)
        {
            palette = WidgetTheme.CurrentPalette() with { Text = 0xFFFFFFFF, SecondaryText = 0xCCFFFFFF };
        }
        else if (color is { } argb && !highContrast)
        {
            // With Windows transparency effects off the card is solid, so text is chosen against the colour itself.
            var solid = WidgetTheme.IsTransparencyEnabled() ? argb : argb | 0xFF000000;
            palette = WidgetPalette.ForBackground(solid, app.WallpaperColor);
        }
        else
        {
            palette = WidgetTheme.CurrentPalette();
        }

        return new ThemeInfo(
            ColorMath.ToArgbHex(palette.Tint),
            ColorMath.ToArgbHex(palette.Border),
            ColorMath.ToArgbHex(palette.Text),
            ColorMath.ToArgbHex(palette.SecondaryText),
            ColorMath.ToArgbHex(palette.Tile),
            ColorMath.ToArgbHex(palette.TileHover),
            ColorMath.ToArgbHex(palette.Accent),
            ColorMath.ToArgbHex(palette.GlossVeil),
            ColorMath.ToArgbHex(palette.Gloss),
            ColorMath.ToArgbHex(palette.GlossBounce),
            ColorMath.ToArgbHex(palette.GlossStreak),
            Glossy: widget.Settings.GlossEnabled && !highContrast && card,
            Card: card,
            HighContrast: highContrast);
    }

    private void PublishTheme(PluginWidget widget) =>
        Publish(widget, new WidgetEvent(WidgetEventKind.ThemeChanged, Theme: ThemeFor(widget)));

    private void Publish(PluginWidget widget, WidgetEvent widgetEvent)
    {
        if (_server is { IsCompletedSuccessfully: true } server)
        {
            _ = server.Result.PublishAsync(widget.Settings.Id, widgetEvent).AsTask();
        }
    }

    // ---- The API (IPluginApiHost): each call runs on the UI thread ----

    private Task<T> OnUi<T>(Func<T> work) => app.Dispatcher.InvokeAsync(work).Task;

    private PluginWidget Running(Guid widgetId) =>
        _widgets.FirstOrDefault(widget => widget.Settings.Id == widgetId)
        ?? throw new PluginApiException("This widget is no longer running.");

    private WidgetInfo Describe(PluginWidget widget) => new(
        widget.Settings.Id,
        widget.Manifest.Id,
        widget.Manifest.Name,
        widget.Position,
        widget.Sizes,
        ThemeFor(widget),
        !app.WidgetsHidden,
        MenuItemInfo.From(MergedMenu(widget)));

    private IReadOnlyList<WidgetMenuItem> MergedMenu(PluginWidget widget) =>
        WidgetMenuMerge.Merge(widget.PluginMenuItems, PluginWidgetMenu.Defaults(widget, app), widget.IncludeDefaultMenu);

    Task<WidgetInfo> IPluginApiHost.GetWidgetAsync(Guid widgetId) => OnUi(() => Describe(Running(widgetId)));

    Task<IReadOnlyList<MenuItemInfo>> IPluginApiHost.GetDefaultMenuAsync(Guid widgetId) =>
        OnUi(() => MenuItemInfo.From(PluginWidgetMenu.Defaults(Running(widgetId), app)));

    Task<SizesInfo> IPluginApiHost.GetSizesAsync(Guid widgetId) => OnUi(() => Running(widgetId).Sizes);

    Task<ThemeInfo> IPluginApiHost.GetThemeAsync(Guid widgetId) => OnUi(() => ThemeFor(Running(widgetId)));

    Task<PositionInfo?> IPluginApiHost.GetPositionAsync(Guid widgetId) => OnUi<PositionInfo?>(() =>
    {
        if (_widgets.FirstOrDefault(widget => widget.Settings.Id == widgetId) is { } plugin)
        {
            return plugin.Position;
        }

        return app.Widgets.FirstOrDefault(folder => folder.Settings.Id == widgetId) is { } folderWidget
            ? new PositionInfo(folderWidget.Settings.Left, folderWidget.Settings.Top)
            : null;
    });

    Task<IReadOnlyList<WidgetSummary>> IPluginApiHost.GetWidgetsAsync() => OnUi<IReadOnlyList<WidgetSummary>>(() =>
    {
        var order = app.Settings.LayerOrder;
        return app.LayeredWidgets
            .Select(layered => layered switch
            {
                PluginWidget plugin => new WidgetSummary(
                    plugin.Settings.Id, WidgetKind.Plugin, plugin.Manifest.Id, plugin.Position,
                    new BoxSizeInfo(plugin.OuterSize.Width, plugin.OuterSize.Height), plugin.Settings.AlwaysOnTop),
                _ => new WidgetSummary(
                    layered.WidgetId, WidgetKind.Folder, null,
                    new PositionInfo(layered.Bounds.Left, layered.Bounds.Top),
                    new BoxSizeInfo(layered.Bounds.Width, layered.Bounds.Height), layered.AlwaysOnTop),
            })
            .OrderBy(summary => order.IndexOf(summary.Id) is var index and >= 0 ? index : int.MaxValue)
            .ToList();
    });

    Task<IReadOnlyList<MenuItemInfo>> IPluginApiHost.MergeMenuAsync(Guid widgetId, IReadOnlyList<MenuItemInput> items, bool includeDefault) =>
        OnUi(() =>
        {
            var widget = Running(widgetId);
            var models = items.Select(item => item.ToModel()).ToList();
            var errors = WidgetMenuMerge.Validate(models, PluginWidgetMenu.Defaults(widget, app));
            if (errors.Count > 0)
            {
                throw new PluginApiException(string.Join(" ", errors));
            }

            widget.PluginMenuItems = models;
            widget.IncludeDefaultMenu = includeDefault;
            return MenuItemInfo.From(MergedMenu(widget));
        });

    Task<bool> IPluginApiHost.InvokeMenuItemAsync(Guid widgetId, string id) => OnUi(() =>
    {
        var widget = Running(widgetId);
        var item = WidgetMenuMerge.Find(PluginWidgetMenu.Defaults(widget, app), id);
        if (item is null || !item.Enabled || item.Children is { Count: > 0 })
        {
            return false;
        }

        // Some items open a dialog; run them after answering, so the request isn't held open until it closes.
        app.Dispatcher.BeginInvoke(() => PluginWidgetMenu.Invoke(widget, app, id));
        return true;
    });

    Task<WidgetInfo> IPluginApiHost.RegisterWindowAsync(Guid widgetId, long hwnd) => OnUi(() =>
    {
        var widget = Running(widgetId);
        var handle = new IntPtr(hwnd);

        // Only the widget's own window: never GlassLedge's, another plugin's or some other program's.
        NativeMethods.GetWindowThreadProcessId(handle, out var owner);
        if (!NativeMethods.IsWindow(handle) || widget.Process is not { } process || owner != (uint)process.Id)
        {
            throw new PluginApiException("That window doesn't belong to this plugin's program.");
        }

        widget.Handle = handle;
        DesktopAttachment.Attach(handle);
        app.RestackWidgets();
        return Describe(widget);
    });

    Task<PositionInfo> IPluginApiHost.ReportMoveAsync(Guid widgetId, double x, double y) => OnUi(() =>
    {
        var widget = Running(widgetId);
        if (!double.IsFinite(x) || !double.IsFinite(y))
        {
            throw new PluginApiException("The position must be two ordinary numbers.");
        }

        (widget.Settings.Left, widget.Settings.Top) = (x, y);
        widget.KeepOnScreen();
        app.SaveSettings();
        app.RestackWidgets();
        return widget.Position;
    });

    Task<bool> IPluginApiHost.OpenMenuAsync(Guid widgetId) => OnUi(() =>
    {
        var widget = Running(widgetId);
        PluginWidgetMenu.Show(
            MergedMenu(widget),
            widget,
            app,
            id => Publish(widget, new WidgetEvent(WidgetEventKind.MenuItemClicked, MenuItemId: id)));
        return true;
    });

    bool IPluginApiHost.OpenUri(string uri)
    {
        // Web addresses only: a plugin can't use this to start a program or open a file.
        if (!Uri.TryCreate(uri, UriKind.Absolute, out var parsed) || parsed.Scheme is not ("http" or "https"))
        {
            return false;
        }

        try
        {
            Process.Start(new ProcessStartInfo(parsed.AbsoluteUri) { UseShellExecute = true });
            return true;
        }
        catch (Win32Exception)
        {
            return false;
        }
    }

    Task<bool> IPluginApiHost.RestackAsync() => OnUi(() =>
    {
        app.RestackWidgets();
        return true;
    });
}
