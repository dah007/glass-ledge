using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using GlassLedge.PluginApi;

namespace GlassLedge.Plugins.Clock;

/// <summary>
/// One Clock pane: a <see cref="ClockDisplay"/> in a <see cref="Viewbox"/>, so it scales with the pane's Size
/// (plugin.json's "sizes" are square), ticking on every second. Ships with <c>chrome: "none"</c>, so there is
/// no glass card outside Windows High Contrast; a soft shadow keeps it readable over light wallpaper.
/// <para>
/// The pane's right-click menu (through <see cref="IWidgetMenu"/>) offers <b>Clock type</b> (Digital, Orbit,
/// Dial or Fill) for a quick switch, saved as soon as it's picked, and <b>Clock settings…</b> for that plus the
/// caption, 12/24-hour time, seconds, the date and the colours. All of it is saved per pane.
/// </para>
/// </summary>
internal sealed class ClockView : Viewbox, IWidgetMenu
{
    private readonly IWidgetContext _context;
    private readonly ClockStore _store;
    private readonly DispatcherTimer _timer;
    private ClockSettingsWindow? _settingsWindow;

    internal ClockView(IWidgetContext context, ClockStore? store = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        _store = store ?? ClockStore.ForCurrentUser();
        Settings = _store.Load(context.WidgetId, context.PreviousPluginId);

        Stretch = Stretch.Uniform;
        Display = new ClockDisplay();
        Child = Display;
        Display.Apply(Settings, SystemParameters.HighContrast);
        SystemParameters.StaticPropertyChanged += OnSystemParameterChanged;

        Refresh();
        _timer = new DispatcherTimer { Interval = TimeUntilNextSecond(DateTime.Now) };
        _timer.Tick += (_, _) => Tick();
        _timer.Start();
        context.Closed += (_, _) =>
        {
            _timer.Stop();
            SystemParameters.StaticPropertyChanged -= OnSystemParameterChanged;
            _settingsWindow?.Close();
        };
    }

    internal ClockDisplay Display { get; }

    internal DispatcherTimer Timer => _timer;

    /// <summary>The settings showing now (the saved ones, or a preview while the settings window is open).</summary>
    internal ClockSettings Settings { get; private set; }

    /// <inheritdoc />
    public IEnumerable<MenuItem> CreateMenuItems()
    {
        var typeMenu = new MenuItem { Header = "Clock type" };
        foreach (var kind in Enum.GetValues<ClockFaceKind>())
        {
            var typeItem = new MenuItem { Header = kind.ToString(), IsCheckable = true, IsChecked = Settings.Face == kind };
            typeItem.Click += (_, _) => Save(Settings with { Face = kind });
            typeMenu.Items.Add(typeItem);
        }

        yield return typeMenu;

        var item = new MenuItem { Header = "Clock settings…" };
        item.Click += (_, _) => OpenSettings();
        yield return item;
    }

    /// <summary>Opens the settings window, or brings it forward if it's already open.</summary>
    internal void OpenSettings()
    {
        if (_settingsWindow is not null)
        {
            _settingsWindow.Activate();
            return;
        }

        var saved = Settings;
        var window = new ClockSettingsWindow(saved, Preview);
        _settingsWindow = window;
        window.Closed += (_, _) =>
        {
            if (window.Accepted)
            {
                Save(window.Result);
            }
            else
            {
                Preview(saved); // Cancel: put the saved settings back
            }

            _settingsWindow = null;
        };
        window.Show();
    }

    /// <summary>Shows and saves new settings for this pane.</summary>
    internal void Save(ClockSettings settings)
    {
        Preview(settings);
        _store.Save(_context.WidgetId, settings);
    }

    /// <summary>Shows settings without saving them: the settings window's live preview.</summary>
    internal void Preview(ClockSettings settings)
    {
        Settings = settings;
        Display.Apply(settings, SystemParameters.HighContrast);
        Refresh();
    }

    /// <summary>Re-reads the time and redraws. Called on every tick, and once up front.</summary>
    internal void Refresh()
    {
        var now = DateTime.Now;
        Display.Show(now);
        var spoken = Settings.HourMinute(now) + (Settings.AmPm(now) is { Length: > 0 } amPm ? " " + amPm : "");
        var caption = Settings.Caption.Trim();
        AutomationProperties.SetName(this, caption.Length > 0 ? $"Clock, {caption}, {spoken}" : $"Clock, {spoken}");
    }

    /// <summary>The gap from <paramref name="now"/> to the next whole second (never zero, so the timer always waits).</summary>
    internal static TimeSpan TimeUntilNextSecond(DateTime now) => TimeSpan.FromMilliseconds(Math.Max(1, 1000 - now.Millisecond));

    private void Tick()
    {
        Refresh();
        _timer.Interval = TimeUntilNextSecond(DateTime.Now);
    }

    private void OnSystemParameterChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemParameters.HighContrast))
        {
            Display.Apply(Settings, SystemParameters.HighContrast);
        }
    }
}
