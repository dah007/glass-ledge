using System.Diagnostics;
using System.Drawing;
using System.Drawing.Imaging;
using FlaUI.Core.AutomationElements;
using FlaUI.Core.Capturing;
using FlaUI.Core.Definitions;
using FlaUI.Core.Input;
using FlaUI.Core.Tools;
using FlaUI.Core.WindowsAPI;
using FlaUI.UIA3;
using GlassLedge.Core.Models;
using GlassLedge.TestSupport;

namespace GlassLedge.E2E;

/// <summary>
/// Retakes the pictures in <c>screenshots\</c> (and the copies the website uses in <c>docs\assets\</c>) from the
/// real app, on a sample desktop: four folder panes over sample folders, plus the Search box and Clock plugins.
/// <para>
/// This is a tool, not a test. It does nothing unless <c>GLASSLEDGE_SCREENSHOTS=1</c>, so CI and everyday
/// E2E runs pass straight through it. <c>build\take-screenshots.ps1</c> sets that and runs only this class.
/// It drives the real mouse and keyboard and presses Win+D first, so leave the PC alone while it runs.
/// One picture that can't be taken (the tray icon can be hard to reach) doesn't stop the others; the run
/// lists every miss at the end.
/// </para>
/// </summary>
[Trait("Category", "Screenshots")]
public sealed class ScreenshotTests
{
    private const string EnabledVariable = "GLASSLEDGE_SCREENSHOTS";

    /// <summary>Pictures the website shows too, copied into docs\assets under the same name.</summary>
    private static readonly string[] WebsiteCopies = ["4-windows.png", "colorpicker.png", "folder-right-click.png", "layer-menu.png", "tray-menu.png"];

    /// <summary>The sample panes, by window title.</summary>
    private static readonly string[] PaneTitles = ["Documents", "Projects", "Downloads", "Photos", "Search box", "Clock"];

    private readonly List<string> _misses = [];
    private readonly List<string> _saved = [];
    private string _screenshotsDir = "";
    private Process? _process;

    [Fact]
    public void TakeAll()
    {
        if (Environment.GetEnvironmentVariable(EnabledVariable) != "1")
        {
            return; // see the class summary
        }

        var repoRoot = FindRepoRoot();
        _screenshotsDir = Path.Combine(repoRoot, "screenshots");

        using var samples = new TempDirectory();
        var documents = SampleFolders.Create(samples.Path);

        using var env = new IsolatedAppEnvironment();
        var weatherPaneId = Guid.NewGuid();
        SeedWeatherSettings(env, weatherPaneId);

        var process = env.Launch(
            widgets:
            [
                new FolderWindowSettings { FolderPath = documents.Documents, Size = WidgetSize.Medium, Left = 80, Top = 80 },
                new FolderWindowSettings { FolderPath = documents.Projects, Size = WidgetSize.Large, Left = 464, Top = 80, BackgroundColor = "#B82B3080" },
                new FolderWindowSettings { FolderPath = documents.Downloads, Size = WidgetSize.Small, Left = 80, Top = 270, IsCollapsed = true },
                new FolderWindowSettings { FolderPath = documents.Photos, Size = WidgetSize.Small, Left = 270, Top = 270 },
            ],
            configure: settings =>
            {
                settings.AllowPlugins = true;
                settings.PluginWidgets.Add(new PluginWidgetSettings { PluginId = "search-box", Left = 80, Top = 460 });
                settings.PluginWidgets.Add(new PluginWidgetSettings { PluginId = "clock", Left = 464, Top = 482, Size = WidgetSize.Small });
                // Below and well clear of where Projects' context menu can reach (see menuPane below):
                // keeps add-pane-menu.png and friends from showing these panes' icons behind the menu.
                settings.PluginWidgets.Add(new PluginWidgetSettings { PluginId = "fill-gauge", Left = 80, Top = 900, Size = WidgetSize.Medium });
                settings.PluginWidgets.Add(new PluginWidgetSettings { Id = weatherPaneId, PluginId = "weather", Left = 360, Top = 900, Size = WidgetSize.Large });
                settings.PluginWidgets.Add(new PluginWidgetSettings { PluginId = "google-tasks", Left = 760, Top = 900, Size = WidgetSize.Medium });
            });

        _process = process;
        using var automation = new UIA3Automation();
        WaitForPanes(process, PaneTitles);
        WaitForPanes(process, ["Fill gauge", "Weather", "Google Tasks"]);
        Thread.Sleep(5000); // Weather's first Open-Meteo fetch finishing, so it isn't still showing "Loading…"

        // Everything else out of the way; panes stay on the desktop through Win+D.
        Keyboard.TypeSimultaneously(VirtualKeyShort.LWIN, VirtualKeyShort.KEY_D);
        Thread.Sleep(1200);

        // Projects, not Documents: nothing else is placed near it, so a floating menu (or the
        // "Add pane" flyout) never reaches far enough to catch a neighboring pane's icons.
        var menuPane = Pane(process, automation, "Projects");
        var docs = Pane(process, automation, "Documents");
        var clock = Pane(process, automation, "Clock");

        Shot("4-windows.png", () => Save(Union(AllPanes(process, automation)).Inflated(24), "4-windows.png"));
        Shot("folder-right-click.png", () => ShootMenu(process, automation, menuPane, submenu: null, "folder-right-click.png"));
        Shot("layer-menu.png", () => ShootMenu(process, automation, menuPane, submenu: "Layer", "layer-menu.png"));
        Shot("add-pane-menu.png", () => ShootMenu(process, automation, menuPane, submenu: "Add pane", "add-pane-menu.png"));
        Shot("folder-rename.png", () => ShootRename(automation, docs));
        Shot("colorpicker.png", () => ShootColorPicker(process, automation, menuPane));
        Shot("manager.png", () => ShootManager(process, automation, menuPane));
        Shot("search-box.png", () => Save(Pane(process, automation, "Search box").BoundingRectangle.Inflated(12), "search-box.png"));
        Shot("clock.png", () => Save(clock.BoundingRectangle.Inflated(24), "clock.png"));
        Shot("clock-orbit.png", () => ShootClockFace(process, automation, clock, "Orbit", "clock-orbit.png"));
        Shot("clock-dial.png", () => ShootClockFace(process, automation, clock, "Dial", "clock-dial.png"));
        Shot("clock-fill.png", () => ShootClockFace(process, automation, clock, "Fill", "clock-fill.png"));
        Shot("fill-gauge.png", () => Save(Pane(process, automation, "Fill gauge").BoundingRectangle.Inflated(12), "fill-gauge.png"));
        Shot("weather.png", () => Save(Pane(process, automation, "Weather").BoundingRectangle.Inflated(12), "weather.png"));
        Shot("google-tasks.png", () => Save(Pane(process, automation, "Google Tasks").BoundingRectangle.Inflated(12), "google-tasks.png"));
        Shot("tray-menu.png", () => ShootTray(process, automation));

        foreach (var name in WebsiteCopies.Where(name => _saved.Contains(name)))
        {
            File.Copy(Path.Combine(_screenshotsDir, name), Path.Combine(repoRoot, "docs", "assets", name), overwrite: true);
        }

        Console.WriteLine($"Saved {_saved.Count} pictures to {_screenshotsDir}: {string.Join(", ", _saved)}");
        Assert.True(_misses.Count == 0, "Some pictures weren't taken:\n" + string.Join("\n", _misses));
    }

    // ---- The pictures ----

    /// <summary>Opens the pane's menu (and a submenu, if named) and saves the pane with everything that opened.</summary>
    private void ShootMenu(Process process, UIA3Automation automation, Window pane, string? submenu, string name)
    {
        var before = Handles(process);
        AppAutomation.RaiseForInput(pane);
        pane.RightClick();
        var menu = WaitForNewWindows(process, automation, before, 1);

        if (submenu is not null)
        {
            var item = menu[0].FindFirstDescendant(cf => cf.ByControlType(ControlType.MenuItem).And(cf.ByName(submenu)))
                ?? throw new InvalidOperationException($"No \"{submenu}\" item in the menu.");
            var withMenu = Handles(process);
            item.Patterns.ExpandCollapse.Pattern.Expand();
            menu = [.. menu, .. WaitForNewWindows(process, automation, withMenu, 1)];
        }

        Thread.Sleep(300); // menus fade in
        Save(Union([pane, .. menu]).Inflated(16), name);
        CloseMenus();
    }

    private void ShootRename(UIA3Automation automation, Window pane)
    {
        AppAutomation.ClickContextMenuItem(pane, automation, "Rename");
        Retry.WhileNull(() => pane.FindFirstDescendant(cf => cf.ByControlType(ControlType.Edit)), TimeSpan.FromSeconds(5));
        Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_A);
        Keyboard.Type("Paperwork");
        Thread.Sleep(300);
        Save(pane.BoundingRectangle.Inflated(16), "folder-rename.png");
        Keyboard.Type(VirtualKeyShort.ESCAPE); // cancel: the pane keeps its name
        Thread.Sleep(300);
        if (pane.FindFirstDescendant(cf => cf.ByControlType(ControlType.Edit)) is { IsOffscreen: false })
        {
            // Escape didn't reach the box: put the name back by hand so later shots show "Documents".
            Keyboard.TypeSimultaneously(VirtualKeyShort.CONTROL, VirtualKeyShort.KEY_A);
            Keyboard.Type("Documents");
            Keyboard.Type(VirtualKeyShort.RETURN);
            Thread.Sleep(300);
        }
    }

    /// <summary>
    /// Opens Color… with UI Automation's Invoke rather than a mouse click (a click can land on the wrong item
    /// while the menu is still sliding open). Invoke doesn't return until a modal dialog closes, so it runs
    /// on its own thread while this one photographs the dialog and presses Cancel.
    /// </summary>
    private void ShootColorPicker(Process process, UIA3Automation automation, Window pane)
    {
        var before = Handles(process);
        AppAutomation.RaiseForInput(pane);
        pane.RightClick();
        var menu = WaitForNewWindows(process, automation, before, 1);
        var item = menu[0].FindFirstDescendant(cf => cf.ByControlType(ControlType.MenuItem).And(cf.ByName("Color…")))
            ?? throw new InvalidOperationException("No \"Color…\" item in the pane's menu.");

        var opening = Task.Run(() =>
        {
            try
            {
                item.Patterns.Invoke.Pattern.Invoke();
            }
            catch (Exception ex) when (ex is System.Runtime.InteropServices.COMException or TimeoutException
                                           or FlaUI.Core.Exceptions.ElementNotAvailableException)
            {
                // The menu item goes away with its menu; UI Automation may complain about that.
            }
        });

        var picker = AppAutomation.FindWindowByTitle(process, automation, "Pane color", TimeSpan.FromSeconds(10));
        Thread.Sleep(600);
        Save(picker.BoundingRectangle, "colorpicker.png");

        var cancel = picker.FindFirstDescendant(cf => cf.ByControlType(ControlType.Button).And(cf.ByName("Cancel")));
        if (cancel?.Patterns.Invoke.IsSupported == true)
        {
            cancel.Patterns.Invoke.Pattern.Invoke(); // nothing changes
        }
        else
        {
            picker.Close();
        }

        opening.Wait(TimeSpan.FromSeconds(5));
        Thread.Sleep(300);
    }

    /// <summary>
    /// Opens the Clock's "Clock type" submenu and picks <paramref name="face"/>, then saves the pane.
    /// Mirrors ShootMenu's submenu handling, but ends on the pane alone rather than the menu too,
    /// since by then the menu has already closed and the pane shows the newly chosen face.
    /// </summary>
    private void ShootClockFace(Process process, UIA3Automation automation, Window clock, string face, string name)
    {
        var before = Handles(process);
        AppAutomation.RaiseForInput(clock);
        clock.RightClick();
        var menu = WaitForNewWindows(process, automation, before, 1);

        var typeItem = menu[0].FindFirstDescendant(cf => cf.ByControlType(ControlType.MenuItem).And(cf.ByName("Clock type")))
            ?? throw new InvalidOperationException("No \"Clock type\" item in the Clock's menu.");
        var withMenu = Handles(process);
        typeItem.Patterns.ExpandCollapse.Pattern.Expand();
        var submenu = WaitForNewWindows(process, automation, withMenu, 1);

        var faceItem = submenu[0].FindFirstDescendant(cf => cf.ByControlType(ControlType.MenuItem).And(cf.ByName(face)))
            ?? throw new InvalidOperationException($"No \"{face}\" item in the Clock type submenu.");
        faceItem.Patterns.Invoke.Pattern.Invoke(); // picking a face closes the menu and repaints the pane

        Thread.Sleep(500);
        Save(clock.BoundingRectangle.Inflated(24), name);
    }

    /// <summary>
    /// Writes a Weather pane's settings file directly, before the app ever launches, so the pane shows
    /// real fetched data (a real place, Open-Meteo, already has hours and days) instead of "Loading…" or
    /// the first-run "no place chosen yet" state that would otherwise need interactive city search.
    /// </summary>
    private static void SeedWeatherSettings(IsolatedAppEnvironment env, Guid paneId)
    {
        var dir = Path.Combine(Path.GetDirectoryName(env.SettingsFilePath)!, "plugin-data", "weather");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Combine(dir, $"{paneId:N}.json"), """
            {
              "Provider": "OpenMeteo",
              "Units": "Fahrenheit",
              "Name": "Portland",
              "Region": "Oregon",
              "Country": "United States",
              "Latitude": 45.5152,
              "Longitude": -122.6784,
              "ProtectedKey": null
            }
            """);
    }

    /// <summary>The manager window on its Panes page, then on General.</summary>
    private void ShootManager(Process process, UIA3Automation automation, Window pane)
    {
        AppAutomation.ClickContextMenuItem(pane, automation, "Options");
        var manager = AppAutomation.FindWindowByTitle(process, automation, "GlassLedge", TimeSpan.FromSeconds(5));
        Thread.Sleep(700);
        Save(manager.BoundingRectangle, "manager.png");

        var general = manager.FindFirstDescendant(cf => cf.ByControlType(ControlType.RadioButton).And(cf.ByName("General")))
            ?? throw new InvalidOperationException("The manager's General page button wasn't found.");
        general.AsRadioButton().IsChecked = true;
        Thread.Sleep(500);
        Save(manager.BoundingRectangle, "manager-general.png");

        manager.Close();
        Thread.Sleep(300);
    }

    /// <summary>
    /// The tray icon and its menu. Windows may have tucked the icon into the hidden-icons flyout, so that is
    /// opened when the icon isn't on the taskbar itself.
    /// </summary>
    private void ShootTray(Process process, UIA3Automation automation)
    {
        var desktop = automation.GetDesktop();
        AutomationElement? FindIcon() => desktop.FindFirstDescendant(cf =>
            cf.ByControlType(ControlType.Button).And(cf.ByName("GlassLedge")));

        var icon = FindIcon();
        if (icon is null)
        {
            var chevron = desktop.FindFirstDescendant(cf => cf.ByControlType(ControlType.Button).And(cf.ByName("Show Hidden Icons")))
                ?? desktop.FindFirstDescendant(cf => cf.ByControlType(ControlType.Button).And(cf.ByName("Show hidden icons")));
            chevron?.Click();
            Thread.Sleep(800);
            icon = Retry.WhileNull(FindIcon, TimeSpan.FromSeconds(3)).Result;
        }

        if (icon is null)
        {
            throw new InvalidOperationException("The GlassLedge tray icon wasn't found on the taskbar or in the hidden icons.");
        }

        var iconBounds = icon.BoundingRectangle;
        Save(new Rectangle(iconBounds.X - 70, iconBounds.Y - 26, iconBounds.Width + 140, iconBounds.Height + 52), "trayicon.png");

        var before = Handles(process);
        icon.RightClick();
        var menu = WaitForNewWindows(process, automation, before, 1);
        Thread.Sleep(300);
        Save(Union(menu), "tray-menu.png");
        CloseMenus();
    }

    // ---- Helpers ----

    private void Shot(string name, Action take)
    {
        try
        {
            take();
        }
        catch (Exception ex)
        {
            _misses.Add($"{name}: {ex.Message.Split(". Windows owned by the app process")[0]}");
            try
            {
                CloseMenus();
            }
            catch (InvalidOperationException stuck)
            {
                _misses.Add($"(after {name}) {stuck.Message}");
            }
        }
    }

    private void Save(Rectangle area, string name)
    {
        using var image = Capture.Rectangle(area);
        image.Bitmap.Save(Path.Combine(_screenshotsDir, name), ImageFormat.Png);
        _saved.Add(name);
    }

    /// <summary>
    /// Closes any menu the app has open. Escape alone isn't enough: a pane never takes keyboard focus (it
    /// stays on the desktop layer), so its menu doesn't hear the key. Clicking an empty spot of the desktop
    /// closes it, the same as for a person. Waits until the menus are really gone, so the next right-click
    /// opens a fresh one.
    /// </summary>
    private void CloseMenus()
    {
        bool AnyMenuOpen() => OpenMenus().Any();

        Keyboard.Type(VirtualKeyShort.ESCAPE);
        Thread.Sleep(150);
        for (var attempt = 0; attempt < 3 && AnyMenuOpen(); attempt++)
        {
            // Bottom-right of the work area, left of the taskbar clock: no pane is put there.
            var area = SystemInformationWorkArea();
            Mouse.LeftClick(new Point(area.Right - 40, area.Bottom - 40));
            Thread.Sleep(300);
        }

        if (AnyMenuOpen())
        {
            throw new InvalidOperationException("A menu stayed open and couldn't be closed.");
        }
    }

    /// <summary>The app's open menus and submenus: visible WPF windows with no title.</summary>
    private IEnumerable<ProcessWindows.Info> OpenMenus() =>
        ProcessWindows.FindVisibleWpfWindows(_process!.Id).Where(w => w.Title.Length == 0);

    private static Rectangle SystemInformationWorkArea()
    {
        var area = new Rect();
        SystemParametersInfo(SpiGetWorkArea, 0, ref area, 0);
        return Rectangle.FromLTRB(area.Left, area.Top, area.Right, area.Bottom);
    }

    private const uint SpiGetWorkArea = 0x0030;

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct Rect
    {
        public int Left;
        public int Top;
        public int Right;
        public int Bottom;
    }

    [System.Runtime.InteropServices.DllImport("user32.dll")]
    private static extern bool SystemParametersInfo(uint action, uint param, ref Rect value, uint winIni);

    private static HashSet<IntPtr> Handles(Process process) =>
        ProcessWindows.FindVisibleWpfWindows(process.Id).Select(w => w.Handle).ToHashSet();

    /// <summary>Waits for the app to show at least <paramref name="count"/> windows it didn't have before (menus are their own windows).</summary>
    private static List<AutomationElement> WaitForNewWindows(Process process, UIA3Automation automation, HashSet<IntPtr> before, int count)
    {
        var found = Retry.WhileNull(
            () =>
            {
                var fresh = ProcessWindows.FindVisibleWpfWindows(process.Id).Where(w => !before.Contains(w.Handle)).ToList();
                return fresh.Count >= count ? fresh : null;
            },
            AppAutomation.DefaultTimeout).Result
            ?? throw new InvalidOperationException("The menu never opened.");

        return found.Select(w => (AutomationElement)automation.FromHandle(w.Handle)).ToList();
    }

    private static void WaitForPanes(Process process, string[] titles)
    {
        var ready = Retry.WhileFalse(
            () =>
            {
                var shown = ProcessWindows.FindVisibleWpfWindows(process.Id).Select(w => w.Title).ToHashSet();
                return titles.All(shown.Contains);
            },
            TimeSpan.FromSeconds(20)).Result;

        if (!ready)
        {
            throw new InvalidOperationException(
                "Not every sample pane appeared. Windows: " + string.Join("; ", ProcessWindows.List(process.Id)));
        }

        Thread.Sleep(1500); // icons and thumbnails load after the windows appear
    }

    private static Window Pane(Process process, UIA3Automation automation, string title) =>
        AppAutomation.FindWindowByTitle(process, automation, title, AppAutomation.DefaultTimeout);

    private static List<AutomationElement> AllPanes(Process process, UIA3Automation automation) =>
        PaneTitles
            .Select(title => (AutomationElement)Pane(process, automation, title))
            .ToList();

    private static Rectangle Union(IEnumerable<AutomationElement> elements) =>
        elements.Select(element => element.BoundingRectangle).Aggregate(Rectangle.Union);

    private static string FindRepoRoot()
    {
        for (var dir = new DirectoryInfo(AppContext.BaseDirectory); dir is not null; dir = dir.Parent)
        {
            if (File.Exists(Path.Combine(dir.FullName, "GlassLedge.slnx")))
            {
                return dir.FullName;
            }
        }

        throw new InvalidOperationException("Couldn't find GlassLedge.slnx above " + AppContext.BaseDirectory);
    }
}

/// <summary>Sample folders with believable contents, so the panes in the pictures look lived in.</summary>
internal sealed record SampleFolders(string Documents, string Projects, string Downloads, string Photos)
{
    public static SampleFolders Create(string root)
    {
        var documents = Folder(root, "Documents",
            ["Budget 2027.xlsx", "Lease.docx", "Insurance.pdf", "Notes.txt", "Resume.docx", "Warranty.pdf"],
            ["Taxes", "Receipts"]);
        var projects = Folder(root, "Projects",
            ["README.md", "Roadmap.xlsx", "todo.txt", "release-notes.md"],
            ["glass-ledge", "f1speed", "dah007.dev", "sandbox", "scripts", "archive", "assets"]);
        var downloads = Folder(root, "Downloads",
            [.. Enumerable.Range(1, 9).Select(i => $"report-{i}.pdf"), "fonts.zip", "setup.msi", "Ticket.pdf", "notes.txt"],
            []);
        var photos = Folder(root, "Photos", [], []);
        Color[] tints = [Color.FromArgb(0x2B, 0x30, 0x80), Color.FromArgb(0xFF, 0x6F, 0x5E), Color.FromArgb(0x3C, 0xCF, 0x91), Color.FromArgb(0x4C, 0xB3, 0xFF)];
        for (var i = 0; i < tints.Length; i++)
        {
            Thumbnail(Path.Combine(photos, $"IMG_20{41 + i}.png"), tints[i]);
        }

        return new SampleFolders(documents, projects, downloads, photos);
    }

    private static string Folder(string root, string name, string[] files, string[] subfolders)
    {
        var path = Path.Combine(root, name);
        Directory.CreateDirectory(path);
        foreach (var sub in subfolders)
        {
            Directory.CreateDirectory(Path.Combine(path, sub));
        }

        foreach (var file in files)
        {
            File.WriteAllText(Path.Combine(path, file), "");
        }

        return path;
    }

    /// <summary>A small picture (a soft two-colour gradient), so Windows has a real thumbnail to show.</summary>
    private static void Thumbnail(string path, Color tint)
    {
        using var bitmap = new Bitmap(256, 256);
        using (var graphics = Graphics.FromImage(bitmap))
        using (var brush = new System.Drawing.Drawing2D.LinearGradientBrush(
                   new Rectangle(0, 0, 256, 256), tint, Color.FromArgb(0x13, 0x15, 0x3D), 45f))
        {
            graphics.FillRectangle(brush, 0, 0, 256, 256);
        }

        bitmap.Save(path, ImageFormat.Png);
    }
}

/// <summary>Rectangle helpers that read better inline.</summary>
internal static class RectangleExtensions
{
    public static Rectangle Inflated(this Rectangle rectangle, int by) =>
        new(rectangle.X - by, rectangle.Y - by, rectangle.Width + (2 * by), rectangle.Height + (2 * by));
}
