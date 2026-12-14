using System.Net.Http;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using GlassLedge.PluginApi;

namespace GlassLedge.Plugins.Weather;

/// <summary>
/// Weather settings for one pane: search for a place by city name, pick the provider (and, for OpenWeatherMap,
/// paste your API key), and °F or °C. OK saves and fetches; Cancel changes nothing. Built in code, in the
/// Orbit 3a dark style, so the plugin needs no XAML or resources from GlassLedge.
/// </summary>
internal sealed class WeatherSettingsWindow : Window
{
    private static readonly Color Dusk = Color.FromRgb(0x1B, 0x1E, 0x36);
    private static readonly Color Row = Color.FromRgb(0x23, 0x27, 0x4A);
    private static readonly Color Secondary = Color.FromRgb(0xB7, 0xBB, 0xD6);
    private static readonly Color Periwinkle = Color.FromRgb(0x94, 0x9F, 0xE3);
    private static readonly Color Night = Color.FromRgb(0x13, 0x15, 0x3D);
    private static readonly Color Hairline = Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF);
    private static readonly Color Warning = Color.FromRgb(0xFF, 0x9A, 0x8C);

    private readonly IWidgetContext _context;
    private readonly TextBox _search;
    private readonly ListBox _results = new();
    private readonly TextBlock _searchStatus = Small("", Secondary);
    private readonly TextBlock _chosen = new() { FontWeight = FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap };
    private readonly List<Button> _providerButtons = [];
    private readonly List<Button> _unitButtons = [];
    private readonly TextBlock _providerNote = Small("", Secondary);
    private readonly StackPanel _keyPanel = new() { Margin = new Thickness(0, 10, 0, 0) };
    private readonly TextBox _key;
    private readonly TextBlock _problem = Small("", Warning);
    private readonly Button _ok;
    private CancellationTokenSource? _searching;

    internal WeatherSettingsWindow(WeatherSettings start, IWidgetContext context)
    {
        Result = start;
        _context = context;

        Title = "Weather settings";
        SizeToContent = SizeToContent.WidthAndHeight;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Topmost = true;
        Background = new SolidColorBrush(Dusk);
        Foreground = Brushes.White;
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        FontSize = 14;

        var root = new StackPanel { Margin = new Thickness(24), Width = 420 };

        root.Children.Add(Heading("Place", first: true));
        var searchRow = new DockPanel();
        var find = MakeButton("Search", primary: false);
        find.Margin = new Thickness(8, 0, 0, 0);
        DockPanel.SetDock(find, Dock.Right);
        searchRow.Children.Add(find);
        _search = Input("City name, e.g. Portland");
        searchRow.Children.Add(_search);
        root.Children.Add(searchRow);
        find.Click += async (_, _) => await SearchAsync();
        _search.KeyDown += async (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                await SearchAsync();
            }
        };
        root.Children.Add(_searchStatus);

        _results.MaxHeight = 180;
        _results.Margin = new Thickness(0, 6, 0, 0);
        _results.Background = new SolidColorBrush(Night);
        _results.Foreground = Brushes.White;
        _results.BorderBrush = new SolidColorBrush(Hairline);
        _results.Visibility = Visibility.Collapsed;
        _results.SelectionChanged += (_, _) =>
        {
            if (_results.SelectedItem is ListBoxItem { Tag: WeatherLocation place })
            {
                Result = Result with { Location = place };
                Refresh();
            }
        };
        System.Windows.Automation.AutomationProperties.SetName(_results, "Matching places");
        root.Children.Add(_results);
        _chosen.Margin = new Thickness(0, 8, 0, 0);
        root.Children.Add(_chosen);

        root.Children.Add(Heading("Provider"));
        var kinds = Enum.GetValues<WeatherProviderKind>();
        root.Children.Add(Segments(kinds.Select(WeatherProviders.NameOf).ToArray(), _providerButtons, i => { Result = Result with { Provider = kinds[i] }; Refresh(); }));
        _providerNote.Margin = new Thickness(0, 6, 0, 0);
        root.Children.Add(_providerNote);

        _keyPanel.Children.Add(Small("OpenWeatherMap API key", Secondary));
        _key = Input("Paste your key");
        _key.Text = start.ApiKey;
        _key.FontFamily = new FontFamily("Cascadia Mono, Consolas");
        _key.TextChanged += (_, _) => { Result = Result with { ApiKey = _key.Text.Trim() }; Refresh(); };
        _keyPanel.Children.Add(_key);
        var getKey = new Button
        {
            Content = "Get a free key at openweathermap.org", Padding = new Thickness(0), Margin = new Thickness(0, 6, 0, 0), HorizontalAlignment = HorizontalAlignment.Left,
            Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = new SolidColorBrush(Periwinkle), Cursor = Cursors.Hand,
        };
        getKey.Click += (_, _) => _context.TryOpenUri(new Uri("https://home.openweathermap.org/users/sign_up"));
        _keyPanel.Children.Add(getKey);
        root.Children.Add(_keyPanel);

        root.Children.Add(Heading("Units"));
        root.Children.Add(Segments(["°F, mph", "°C, km/h"], _unitButtons, i => { Result = Result with { Units = (TemperatureUnit)i }; Refresh(); }));

        _problem.Margin = new Thickness(0, 16, 0, 0);
        root.Children.Add(_problem);

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 16, 0, 0) };
        var cancel = MakeButton("Cancel", primary: false);
        cancel.IsCancel = true;
        cancel.Click += (_, _) => Close();
        _ok = MakeButton("OK", primary: true);
        _ok.IsDefault = false; // Enter searches while typing a city
        _ok.Click += (_, _) => { Accepted = true; Close(); };
        buttons.Children.Add(cancel);
        buttons.Children.Add(_ok);
        root.Children.Add(buttons);

        Content = root;
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                Close();
            }
        };
        Loaded += (_, _) => _search.Focus();
        Refresh();
    }

    internal WeatherSettings Result { get; private set; }

    /// <summary>True once OK is pressed. The window is not modal, so this stands in for DialogResult.</summary>
    internal bool Accepted { get; private set; }

    /// <summary>Why OK is off, or null when the settings are complete.</summary>
    internal static string? Problem(WeatherSettings settings) =>
        settings.Location is null ? "Search for a place and pick it from the list."
        : settings.Provider == WeatherProviderKind.OpenWeatherMap && string.IsNullOrWhiteSpace(settings.ApiKey) ? "OpenWeatherMap needs your API key."
        : null;

    internal static string NoteFor(WeatherProviderKind kind) => kind switch
    {
        WeatherProviderKind.NationalWeatherService => "Free, no key. US locations only. Doesn't report sunrise, sunset or feels-like.",
        WeatherProviderKind.OpenWeatherMap => "Worldwide, with your own free API key. Its forecast comes in 3-hour steps.",
        _ => "Free, worldwide, no key needed.",
    };

    private async Task SearchAsync()
    {
        _searching?.Cancel();
        var searching = _searching = new CancellationTokenSource();
        _searchStatus.Text = "Searching…";
        try
        {
            var places = await CitySearch.FindAsync(_search.Text, searching.Token);
            _results.Items.Clear();
            foreach (var place in places)
            {
                _results.Items.Add(new ListBoxItem { Content = place.Describe(), Tag = place, Padding = new Thickness(8, 4, 8, 4), Foreground = Brushes.White });
            }

            _results.Visibility = places.Count > 0 ? Visibility.Visible : Visibility.Collapsed;
            _searchStatus.Text = places.Count > 0 ? "Pick one:" : "No places found. Try another spelling, or a nearby city.";
        }
        catch (OperationCanceledException) when (searching.IsCancellationRequested)
        {
            // a newer search took over
        }
        catch (Exception ex) when (ex is HttpRequestException or TaskCanceledException or WeatherException or System.Text.Json.JsonException)
        {
            _searchStatus.Text = "Couldn't search right now. Check the connection and try again.";
        }
    }

    private void Refresh()
    {
        _chosen.Text = Result.Location is { } place ? $"Showing: {place.Describe()}" : "";
        Select(_providerButtons, (int)Result.Provider);
        Select(_unitButtons, (int)Result.Units);
        _providerNote.Text = NoteFor(Result.Provider);
        _keyPanel.Visibility = Result.Provider == WeatherProviderKind.OpenWeatherMap ? Visibility.Visible : Visibility.Collapsed;
        var problem = Problem(Result);
        _problem.Text = problem ?? "";
        _problem.Visibility = problem is null ? Visibility.Collapsed : Visibility.Visible;
        if (_ok is not null)
        {
            _ok.IsEnabled = problem is null;
        }
    }

    private static UIElement Segments(string[] labels, List<Button> buttons, Action<int> pick)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        for (var i = 0; i < labels.Length; i++)
        {
            var index = i;
            var button = new Button
            {
                Content = labels[i], Padding = new Thickness(12, 5, 12, 5), Margin = new Thickness(0, 0, 6, 0), MinHeight = 32,
                Foreground = Brushes.White, BorderBrush = new SolidColorBrush(Hairline), BorderThickness = new Thickness(1), Cursor = Cursors.Hand,
            };
            button.Click += (_, _) => pick(index);
            buttons.Add(button);
            panel.Children.Add(button);
        }

        return panel;
    }

    private static void Select(List<Button> buttons, int selected)
    {
        for (var i = 0; i < buttons.Count; i++)
        {
            var on = i == selected;
            buttons[i].Background = new SolidColorBrush(on ? Periwinkle : Row);
            buttons[i].Foreground = on ? new SolidColorBrush(Night) : Brushes.White;
            buttons[i].FontWeight = on ? FontWeights.SemiBold : FontWeights.Normal;
            System.Windows.Automation.AutomationProperties.SetItemStatus(buttons[i], on ? "Selected" : "");
        }
    }

    private static TextBox Input(string name)
    {
        var box = new TextBox
        {
            Padding = new Thickness(8, 5, 8, 5), Background = new SolidColorBrush(Night), Foreground = Brushes.White,
            BorderBrush = new SolidColorBrush(Hairline), CaretBrush = Brushes.White,
        };
        System.Windows.Automation.AutomationProperties.SetName(box, name);
        return box;
    }

    private static TextBlock Heading(string text, bool first = false) => new()
    {
        Text = text, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Secondary), FontSize = 12,
        Margin = new Thickness(0, first ? 0 : 18, 0, 6),
    };

    private static TextBlock Small(string text, Color color) => new()
    {
        Text = text, FontSize = 12, Foreground = new SolidColorBrush(color), TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 4, 0, 0),
    };

    private static Button MakeButton(string text, bool primary) => new()
    {
        Content = text, MinWidth = 88, MinHeight = 32, Margin = new Thickness(8, 0, 0, 0), Padding = new Thickness(16, 4, 16, 4),
        Background = primary ? new SolidColorBrush(Periwinkle) : Brushes.Transparent,
        Foreground = primary ? new SolidColorBrush(Night) : Brushes.White,
        BorderBrush = primary ? Brushes.Transparent : new SolidColorBrush(Secondary),
        FontWeight = primary ? FontWeights.SemiBold : FontWeights.Normal,
        Cursor = Cursors.Hand,
    };
}
