using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using GlassLedge.PluginApi;

namespace GlassLedge.Plugins.FillGauge;

/// <summary>
/// One Fill gauge pane: a <see cref="FillFace"/> in a <see cref="Viewbox"/>, so it scales with the pane's
/// Size (plugin.json's "sizes" are square), reading once a second. The background is transparent:
/// plugin.json sets <c>"chrome": "none"</c>, so there is no glass card outside Windows High Contrast.
/// <para>
/// Its right-click menu (through <see cref="IWidgetMenu"/>) picks what it shows (CPU or Memory) and opens
/// <b>Fill colors…</b>. Both are saved per pane. (The time of day is the Clock plugin's Fill face.)
/// </para>
/// </summary>
internal sealed class FillGaugeView : Viewbox, IWidgetMenu
{
    private readonly IWidgetContext _context;
    private readonly FillStore _store;
    private readonly SystemReadings _readings = new();
    private readonly DispatcherTimer _timer;
    private FillColorsWindow? _colorsWindow;
    private double _percent;
    private (FillColors Colors, bool Hot, bool HighContrast)? _painted;

    internal FillGaugeView(IWidgetContext context, FillStore? store = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        _store = store ?? FillStore.ForCurrentUser();
        (Metric, Colors) = _store.Load(context.WidgetId);

        Stretch = Stretch.Uniform;
        Face = new FillFace();
        Child = Face;
        SystemParameters.StaticPropertyChanged += OnSystemParameterChanged;

        Refresh(animate: false);
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => Refresh(animate: true);
        _timer.Start();
        context.Closed += (_, _) =>
        {
            _timer.Stop();
            SystemParameters.StaticPropertyChanged -= OnSystemParameterChanged;
            _colorsWindow?.Close();
        };
    }

    internal FillFace Face { get; }

    internal DispatcherTimer Timer => _timer;

    /// <summary>Whether the gauge is currently painted in the hot colour. Test-only.</summary>
    internal bool IsHot => _painted is { Hot: true };

    internal FillMetric Metric { get; private set; }

    /// <summary>The colours showing now (the saved ones, or a preview while the colour window is open).</summary>
    internal FillColors Colors { get; private set; }

    /// <inheritdoc />
    public IEnumerable<MenuItem> CreateMenuItems()
    {
        var show = new MenuItem { Header = "Show" };
        foreach (var metric in Enum.GetValues<FillMetric>())
        {
            var item = new MenuItem { Header = NameOf(metric), IsCheckable = true, IsChecked = metric == Metric };
            item.Click += (_, _) => SetMetric(metric);
            show.Items.Add(item);
        }

        yield return show;

        var colors = new MenuItem { Header = "Fill colors…" };
        colors.Click += (_, _) => OpenColors();
        yield return colors;
    }

    internal static string NameOf(FillMetric metric) => metric switch
    {
        FillMetric.Cpu => "CPU",
        FillMetric.Memory => "Memory",
        FillMetric.Temperature => "Temperature",
        _ => throw new ArgumentOutOfRangeException(nameof(metric)),
    };

    /// <summary>Switches what the pane measures, and saves it.</summary>
    internal void SetMetric(FillMetric metric)
    {
        Metric = metric;
        _store.Save(_context.WidgetId, Metric, Colors);
        Refresh(animate: true);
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
        var window = new FillColorsWindow(saved, Preview);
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
    internal void SetColors(FillColors colors)
    {
        Preview(colors);
        _store.Save(_context.WidgetId, Metric, colors);
    }

    /// <summary>Shows colours without saving them: the colour window's live preview.</summary>
    internal void Preview(FillColors colors)
    {
        Colors = colors;
        ApplyColors();
    }

    /// <summary>Takes a reading and shows it. Called once a second, and once up front.</summary>
    internal void Refresh(bool animate)
    {
        var (percent, value, label) = Metric switch
        {
            FillMetric.Cpu => Percent(_readings.Cpu(), "CPU"),
            FillMetric.Memory => Percent(SystemReadings.Memory(), "Memory"),
            FillMetric.Temperature => TemperatureReading(),
            _ => throw new ArgumentOutOfRangeException(),
        };

        _percent = percent;
        Face.Show(percent / 100, value, label, animate);
        ApplyColors();
        AutomationProperties.SetName(this, $"Fill gauge, {label} {value}");
    }

    private static (double Percent, string Value, string Label) Percent(double percent, string label) =>
        (percent, $"{Math.Round(percent):0}%", label);

    private static (double Percent, string Value, string Label) TemperatureReading()
    {
        var reading = SystemReadings.Temperature();
        return reading is null
            ? (0, "n/a", "Temp")
            : (Math.Clamp(reading.Value, 0, 100), $"{Math.Round(reading.Value):0}°C", "Temp");
    }

    private void OnSystemParameterChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemParameters.HighContrast))
        {
            ApplyColors();
        }
    }

    /// <summary>
    /// Paints the face when something that affects it changed. Skipping repaints keeps the once-a-second tick
    /// from rebuilding brushes.
    /// </summary>
    private void ApplyColors()
    {
        var highContrast = SystemParameters.HighContrast;
        var hot = _percent >= FillColors.HotAt;
        var state = (Colors, hot, highContrast);
        if (_painted == state)
        {
            return;
        }

        _painted = state;
        if (highContrast)
        {
            Face.PaintHighContrast();
        }
        else
        {
            Face.Paint(Colors, hot);
        }
    }
}
