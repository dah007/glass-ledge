using System.Net.Http;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Threading;
using GlassLedge.PluginApi;

namespace GlassLedge.Plugins.Weather;

/// <summary>
/// One Weather pane. It keeps its own settings (place, provider, units, API key), fetches every 15 minutes,
/// and redraws for the pane's size: Small, Medium, Large or Extra large (see <see cref="WeatherLayouts"/>).
/// If an update fails it keeps showing the last report; with no report yet it says what went wrong.
/// <para>
/// Its right-click menu (through <see cref="IWidgetMenu"/>) has <b>Weather settings…</b> and <b>Refresh now</b>.
/// </para>
/// </summary>
internal sealed class WeatherView : Border, IWidgetMenu
{
    internal static readonly TimeSpan RefreshEvery = TimeSpan.FromMinutes(15);

    private readonly IWidgetContext _context;
    private readonly WeatherStore _store;
    private readonly Func<WeatherProviderKind, IWeatherProvider> _providers;
    private readonly DispatcherTimer _timer;
    private CancellationTokenSource? _fetch;
    private WeatherSettingsWindow? _settingsWindow;
    private string? _error;

    internal WeatherView(IWidgetContext context, WeatherStore? store = null, Func<WeatherProviderKind, IWeatherProvider>? providers = null)
    {
        ArgumentNullException.ThrowIfNull(context);
        _context = context;
        _store = store ?? WeatherStore.ForCurrentUser();
        _providers = providers ?? WeatherProviders.For;
        Settings = _store.Load(context.WidgetId);

        _timer = new DispatcherTimer { Interval = RefreshEvery };
        _timer.Tick += async (_, _) => await RefreshAsync();
        _timer.Start();
        context.SizeChanged += (_, _) => Render();
        context.Closed += (_, _) =>
        {
            _timer.Stop();
            _fetch?.Cancel();
            _settingsWindow?.Close();
        };

        Render();
        Loaded += async (_, _) =>
        {
            if (Report is null)
            {
                await RefreshAsync();
            }
        };
    }

    internal WeatherSettings Settings { get; private set; }

    /// <summary>The last report that arrived, or null.</summary>
    internal WeatherReport? Report { get; private set; }

    internal DispatcherTimer Timer => _timer;

    /// <inheritdoc />
    public IEnumerable<MenuItem> CreateMenuItems()
    {
        var settings = new MenuItem { Header = "Weather settings…" };
        settings.Click += (_, _) => OpenSettings();
        yield return settings;

        var refresh = new MenuItem { Header = "Refresh now", IsEnabled = Settings.Location is not null };
        refresh.Click += async (_, _) => await RefreshAsync();
        yield return refresh;
    }

    internal void OpenSettings()
    {
        if (_settingsWindow is not null)
        {
            _settingsWindow.Activate();
            return;
        }

        var window = new WeatherSettingsWindow(Settings, _context);
        _settingsWindow = window;
        window.Closed += async (_, _) =>
        {
            _settingsWindow = null;
            if (window.Accepted)
            {
                await ApplyAsync(window.Result);
            }
        };
        window.Show();
    }

    /// <summary>Saves new settings and fetches with them. A different place, provider or unit clears the old report.</summary>
    internal async Task ApplyAsync(WeatherSettings settings)
    {
        var changed = settings.Location != Settings.Location || settings.Provider != Settings.Provider || settings.Units != Settings.Units;
        Settings = settings;
        _store.Save(_context.WidgetId, settings);
        if (changed)
        {
            Report = null;
        }

        await RefreshAsync();
    }

    /// <summary>Fetches a fresh report, cancelling any fetch still running, then redraws.</summary>
    internal async Task RefreshAsync()
    {
        if (Settings.Location is not { } location)
        {
            Render();
            return;
        }

        _fetch?.Cancel();
        var fetch = _fetch = new CancellationTokenSource();
        _error = null;
        if (Report is null)
        {
            Child = WeatherLayouts.Message("Loading…", location.Name);
        }

        try
        {
            Report = await _providers(Settings.Provider).FetchAsync(location, Settings.Units, Settings.ApiKey, fetch.Token);
        }
        catch (OperationCanceledException) when (fetch.IsCancellationRequested)
        {
            return; // a newer fetch took over
        }
        catch (WeatherException ex)
        {
            _error = ex.Message;
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or System.Text.Json.JsonException or KeyNotFoundException or InvalidOperationException or FormatException)
        {
            _error = $"Couldn't reach {WeatherProviders.NameOf(Settings.Provider)}. It will try again in a few minutes.";
        }

        Render();
    }

    /// <summary>Draws the current state for the pane's size.</summary>
    internal void Render()
    {
        if (Settings.Location is not { } location)
        {
            Child = WeatherLayouts.Message("Choose a place", "Right-click > Weather settings…");
            AutomationProperties.SetName(this, "Weather, no place chosen");
            return;
        }

        if (Report is not { } report)
        {
            Child = WeatherLayouts.Message(_error is null ? "Loading…" : "No weather yet", _error ?? location.Name);
            AutomationProperties.SetName(this, $"Weather for {location.Name}, {_error ?? "loading"}");
            return;
        }

        Child = WeatherLayouts.Build(_context.Size ?? WidgetSize.Medium, report, Settings, location.Name);
        ToolTip = _error;
        AutomationProperties.SetName(this,
            $"Weather for {location.Name}: {Conditions.Degrees(report.Now.Temperature)}, {report.Now.Description}" + (_error is null ? "" : $". {_error}"));
    }
}
