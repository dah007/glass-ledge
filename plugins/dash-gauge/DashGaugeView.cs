using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using GlassLedge.PluginApi;

namespace GlassLedge.Plugins.DashGauge;

/// <summary>
/// One Dashboard gauge pane: a <see cref="DashFace"/> in a <see cref="Viewbox"/>, so it scales with the pane's
/// Size (plugin.json's "sizes" keep the cluster's 17:10 shape), reading once a second. The background is
/// transparent: plugin.json sets <c>"chrome": "none"</c>, so there is no glass card outside Windows High Contrast.
/// <para>
/// Its right-click menu (through <see cref="IWidgetMenu"/>) picks what each dial shows and the face colouring.
/// All three are saved per pane.
/// </para>
/// </summary>
internal sealed class DashGaugeView : Viewbox, IWidgetMenu
{
    private readonly IWidgetContext _context;
    private readonly DashStore _store;
    private readonly Func<DashMetric, double> _read;
    private readonly DispatcherTimer _timer;
    private (DashFaceStyle Style, bool HighContrast)? _painted;

    /// <param name="context">The pane.</param>
    /// <param name="store">Where settings are saved; tests pass their own.</param>
    /// <param name="read">Takes one reading, 0 to 100; tests pass their own. Called once per metric per tick.</param>
    internal DashGaugeView(IWidgetContext context, DashStore? store = null, Func<DashMetric, double>? read = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        _store = store ?? DashStore.ForCurrentUser();
        _read = read ?? SystemRead();
        Settings = _store.Load(context.WidgetId);

        Stretch = Stretch.Uniform;
        Face = new DashFace();
        Child = Face;
        SystemParameters.StaticPropertyChanged += OnSystemParameterChanged;

        ApplyColors();
        Refresh(animate: false);
        _timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        _timer.Tick += (_, _) => Refresh(animate: true);
        _timer.Start();
        context.Closed += (_, _) =>
        {
            _timer.Stop();
            SystemParameters.StaticPropertyChanged -= OnSystemParameterChanged;
        };
    }

    internal DashFace Face { get; }

    internal DispatcherTimer Timer => _timer;

    internal DashSettings Settings { get; private set; }

    /// <inheritdoc />
    public IEnumerable<MenuItem> CreateMenuItems()
    {
        yield return Choices("Big dial", Enum.GetValues<DashMetric>(), Settings.Big, NameOf, m => Change(Settings with { Big = m }));
        yield return Choices("Small dial", Enum.GetValues<DashMetric>(), Settings.Small, NameOf, m => Change(Settings with { Small = m }));
        yield return Choices("Face", Enum.GetValues<DashFaceStyle>(), Settings.Face, f => f.ToString(), f => Change(Settings with { Face = f }));
    }

    internal static string NameOf(DashMetric metric) => metric switch
    {
        DashMetric.Cpu => "CPU",
        DashMetric.Memory => "Memory",
        _ => throw new ArgumentOutOfRangeException(nameof(metric)),
    };

    /// <summary>The short label printed under a dial's number.</summary>
    internal static string LabelOf(DashMetric metric) => metric switch
    {
        DashMetric.Cpu => "CPU",
        DashMetric.Memory => "MEM",
        _ => throw new ArgumentOutOfRangeException(nameof(metric)),
    };

    /// <summary>Shows and saves new choices.</summary>
    internal void Change(DashSettings settings)
    {
        Settings = settings;
        _store.Save(_context.WidgetId, settings);
        ApplyColors();
        Refresh(animate: true);
    }

    /// <summary>Takes a reading for each dial and shows it. Called once a second, and once up front.</summary>
    internal void Refresh(bool animate)
    {
        // One reading per metric, so two dials on CPU don't split one sample between them.
        var readings = new Dictionary<DashMetric, double>();
        double Read(DashMetric m)
        {
            if (!readings.TryGetValue(m, out var value))
            {
                value = Math.Clamp(_read(m), 0, 100);
                readings[m] = value;
            }

            return value;
        }

        var big = Reading(Settings.Big, Read(Settings.Big));
        var small = Reading(Settings.Small, Read(Settings.Small));
        Face.Show(big, small, animate);
        AutomationProperties.SetName(this,
            $"Dashboard gauge, {NameOf(Settings.Big)} {big.Number}%, {NameOf(Settings.Small)} {small.Number}%");
    }

    internal static DialReading Reading(DashMetric metric, double percent) =>
        new(percent, Math.Round(percent).ToString("0", System.Globalization.CultureInfo.CurrentCulture), "%", LabelOf(metric));

    private static Func<DashMetric, double> SystemRead()
    {
        var readings = new SystemReadings();
        return metric => metric switch
        {
            DashMetric.Cpu => readings.Cpu(),
            DashMetric.Memory => SystemReadings.Memory(),
            _ => 0,
        };
    }

    private static MenuItem Choices<T>(string header, IEnumerable<T> values, T current, Func<T, string> name, Action<T> pick)
        where T : struct, Enum
    {
        var parent = new MenuItem { Header = header };
        foreach (var value in values)
        {
            var item = new MenuItem { Header = name(value), IsCheckable = true, IsChecked = value.Equals(current) };
            item.Click += (_, _) => pick(value);
            parent.Items.Add(item);
        }

        return parent;
    }

    private void OnSystemParameterChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(SystemParameters.HighContrast))
        {
            ApplyColors();
        }
    }

    /// <summary>Repaints the faces only when the colouring or High Contrast changed.</summary>
    private void ApplyColors()
    {
        var state = (Settings.Face, SystemParameters.HighContrast);
        if (_painted == state)
        {
            return;
        }

        _painted = state;
        Face.Paint(DashPalette.For(state.Face, state.HighContrast));
    }
}
