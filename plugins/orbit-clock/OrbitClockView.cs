using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using GlassLedge.PluginApi;

namespace GlassLedge.Plugins.OrbitClock;

/// <summary>
/// One Orbit clock pane: an <see cref="OrbitFace"/> in a <see cref="Viewbox"/>, so it scales with the pane's
/// Size (plugin.json's "sizes" are square), ticking once a second. The background is transparent:
/// plugin.json sets <c>"chrome": "none"</c>, so there is no glass card outside Windows High Contrast.
/// <para>
/// Adds <b>Orbit colors…</b> to the pane's right-click menu (through <see cref="IWidgetMenu"/>), which picks a
/// colour for each ring and the centre. They are saved per pane.
/// </para>
/// </summary>
internal sealed class OrbitClockView : Viewbox, IWidgetMenu
{
    private readonly IWidgetContext _context;
    private readonly OrbitColorStore _store;
    private readonly DispatcherTimer _timer;
    private OrbitColorsWindow? _colorsWindow;

    internal OrbitClockView(IWidgetContext context, OrbitColorStore? store = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        _store = store ?? OrbitColorStore.ForCurrentUser();
        Colors = _store.Load(context.WidgetId);

        Stretch = Stretch.Uniform;
        Face = new OrbitFace();
        Child = Face;
        ApplyColors();
        SystemParameters.StaticPropertyChanged += OnSystemParameterChanged;

        Refresh();
        _timer = new DispatcherTimer { Interval = TimeUntilNextSecond(DateTime.Now) };
        _timer.Tick += (_, _) => Tick();
        _timer.Start();
        context.Closed += (_, _) =>
        {
            _timer.Stop();
            SystemParameters.StaticPropertyChanged -= OnSystemParameterChanged;
            _colorsWindow?.Close();
        };
    }

    internal OrbitFace Face { get; }

    internal TextBlock TimeText => Face.TimeText;

    internal DispatcherTimer Timer => _timer;

    /// <summary>The colours showing now (the saved ones, or a preview while the colour window is open).</summary>
    internal OrbitColors Colors { get; private set; }

    /// <inheritdoc />
    public IEnumerable<MenuItem> CreateMenuItems()
    {
        var item = new MenuItem { Header = "Orbit colors…" };
        item.Click += (_, _) => OpenColors();
        yield return item;
    }

    /// <summary>Opens the colour window, or brings it forward if it's already open.</summary>
    internal void OpenColors()
    {
        if (_colorsWindow is not null)
        {
            _colorsWindow.Activate();
            return;
        }

        var saved = Colors;
        var window = new OrbitColorsWindow(saved, Preview);
        _colorsWindow = window;
        window.Closed += (_, _) =>
        {
            if (window.Accepted)
            {
                SetColors(window.Result);
            }
            else
            {
                Preview(saved); // Cancel: put the saved colours back
            }

            _colorsWindow = null;
        };
        window.Show();
    }

    /// <summary>Shows and saves new colours for this pane.</summary>
    internal void SetColors(OrbitColors colors)
    {
        Preview(colors);
        _store.Save(_context.WidgetId, colors);
    }

    /// <summary>Shows colours without saving them: the colour window's live preview.</summary>
    internal void Preview(OrbitColors colors)
    {
        Colors = colors;
        ApplyColors();
    }

    /// <summary>Re-reads the time and moves the three arcs. Called on every tick, and once up front.</summary>
    internal void Refresh()
    {
        var now = DateTime.Now;
        Face.ShowTime(now);
        AutomationProperties.SetName(this, $"Orbit clock, {now:T}");
    }

    /// <summary>The share of each ring that is filled for a time (see <see cref="OrbitFace.Fractions"/>).</summary>
    internal static (double Seconds, double Minutes, double Hours) Fractions(DateTime time) => OrbitFace.Fractions(time);

    /// <summary>The gap from <paramref name="now"/> to the next whole second (never zero, so the timer always waits).</summary>
    internal static TimeSpan TimeUntilNextSecond(DateTime now) =>
        TimeSpan.FromMilliseconds(Math.Max(1, 1000 - now.Millisecond));

    private void Tick()
    {
        Refresh();
        _timer.Interval = TimeUntilNextSecond(DateTime.Now);
    }

    private void OnSystemParameterChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemParameters.HighContrast))
        {
            ApplyColors();
        }
    }

    private void ApplyColors()
    {
        if (SystemParameters.HighContrast)
        {
            Face.PaintHighContrast();
        }
        else
        {
            Face.Paint(Colors);
        }
    }
}
