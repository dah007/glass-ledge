using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace GlassLedge.Plugins.Clock;

/// <summary>
/// Clock settings for one pane: a live preview on the left; on the right the face, the caption, 12/24-hour
/// time, seconds and date, and the colours (a theme to start from, then each part: click a part, then a
/// swatch, or type a hex code). The pane previews every change too; Cancel puts the saved settings back.
/// Built in code, in the Orbit 3a dark style, so the plugin needs no XAML or resources from GlassLedge.
/// </summary>
internal sealed class ClockSettingsWindow : Window
{
    private static readonly Color Dusk = Color.FromRgb(0x1B, 0x1E, 0x36);
    private static readonly Color Row = Color.FromRgb(0x23, 0x27, 0x4A);
    private static readonly Color RowSelected = Color.FromRgb(0x2F, 0x34, 0x66);
    private static readonly Color Secondary = Color.FromRgb(0xB7, 0xBB, 0xD6);
    private static readonly Color Periwinkle = Color.FromRgb(0x94, 0x9F, 0xE3);
    private static readonly Color Night = Color.FromRgb(0x13, 0x15, 0x3D);
    private static readonly Color Hairline = Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF);

    /// <summary>The swatches: Orbit 3a first, then a few brights and neutrals, then "None" (see-through).</summary>
    internal static readonly (string Name, Color Color)[] Swatches =
    [
        ("Coral", Color.FromRgb(0xFF, 0x6F, 0x5E)), ("Deep coral", Color.FromRgb(0xC1, 0x3A, 0x2B)), ("Salmon", Color.FromRgb(0xFF, 0x9A, 0x8C)),
        ("Periwinkle", Color.FromRgb(0x94, 0x9F, 0xE3)), ("Indigo", Color.FromRgb(0x3A, 0x45, 0xA6)), ("Deep indigo", Color.FromRgb(0x2B, 0x30, 0x80)),
        ("Night", Color.FromRgb(0x13, 0x15, 0x3D)), ("See-through night", Color.FromArgb(0x99, 0x13, 0x15, 0x3D)), ("Frost", Color.FromRgb(0xEE, 0xF0, 0xFB)),
        ("White", Color.FromRgb(0xFF, 0xFF, 0xFF)), ("Mint", Color.FromRgb(0x3C, 0xCF, 0x91)), ("Sky", Color.FromRgb(0x4C, 0xB3, 0xFF)),
        ("Amber", Color.FromRgb(0xFF, 0xB0, 0x20)), ("Lilac", Color.FromRgb(0xC7, 0xB6, 0xFF)), ("Slate", Color.FromRgb(0x7A, 0x83, 0x94)),
        ("None", Color.FromArgb(0, 0, 0, 0)),
    ];

    internal enum Part { Background, Primary, Accent, Text }

    private static readonly string[] FaceNames = ["Digital", "Orbit", "Dial", "Fill"];
    private static readonly string[] HourNames = ["Windows setting", "12-hour", "24-hour"];

    private readonly Action<ClockSettings> _preview;
    private readonly ClockDisplay _display = new();
    private readonly Dictionary<Part, (Border Row, Border Swatch, TextBox Hex)> _rows = [];
    private readonly List<Button> _faceButtons = [];
    private readonly List<Button> _hourButtons = [];
    private readonly List<Button> _themeButtons = [];
    private readonly TextBlock _themeState = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(10, 0, 0, 0), FontSize = 12 };
    private readonly CheckBox _seconds;
    private readonly CheckBox _date;
    private readonly TextBox _caption;
    private Part _selected = Part.Primary;
    private bool _updating;

    internal ClockSettingsWindow(ClockSettings start, Action<ClockSettings> preview)
    {
        Result = start;
        _preview = preview;

        Title = "Clock settings";
        SizeToContent = SizeToContent.WidthAndHeight;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        Topmost = true;
        Background = new SolidColorBrush(Dusk);
        Foreground = Brushes.White;
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        FontSize = 14;

        var root = new DockPanel { Margin = new Thickness(24) };
        root.Children.Add(Buttons());
        var body = new StackPanel { Orientation = Orientation.Horizontal };
        root.Children.Add(body);

        // Preview: the real display at 1.5x, over a dark-to-light background so both kinds of wallpaper show.
        body.Children.Add(new Border
        {
            Width = 260, Height = 260, CornerRadius = new CornerRadius(16), Margin = new Thickness(0, 0, 24, 0), VerticalAlignment = VerticalAlignment.Top,
            Background = new LinearGradientBrush(Color.FromRgb(0x2B, 0x30, 0x80), Color.FromRgb(0xC9, 0xCF, 0xF0), 45),
            Child = new Viewbox { Width = 230, Height = 230, Child = _display },
        });

        var right = new StackPanel { Width = 340 };
        right.Children.Add(Heading("Face", first: true));
        right.Children.Add(Segments(FaceNames, _faceButtons, i => Update(Result with { Face = (ClockFaceKind)i })));

        right.Children.Add(Heading("Caption"));
        _caption = new TextBox
        {
            Text = start.Caption, MaxLength = 40, Padding = new Thickness(8, 5, 8, 5),
            Background = new SolidColorBrush(Night), Foreground = Brushes.White, BorderBrush = new SolidColorBrush(Hairline), CaretBrush = Brushes.White,
        };
        SetAutomationName(_caption, "Caption, shown under the clock");
        _caption.TextChanged += (_, _) =>
        {
            if (!_updating)
            {
                Update(Result with { Caption = _caption.Text });
            }
        };
        right.Children.Add(_caption);
        right.Children.Add(new TextBlock { Text = "Shown under the clock. Leave it empty for none.", FontSize = 12, Foreground = new SolidColorBrush(Secondary), Margin = new Thickness(0, 4, 0, 0) });

        right.Children.Add(Heading("Time"));
        right.Children.Add(Segments(HourNames, _hourButtons, i => Update(Result with { Hours = (HourFormat)i })));
        var checks = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
        _seconds = Check("Show seconds", on => Update(Result with { ShowSeconds = on }));
        _date = Check("Show date", on => Update(Result with { ShowDate = on }));
        checks.Children.Add(_seconds);
        checks.Children.Add(_date);
        right.Children.Add(checks);

        right.Children.Add(Heading("Colors"));
        var themes = new StackPanel { Orientation = Orientation.Horizontal };
        themes.Children.Add(Segments(ClockTheme.All.Select(t => t.Name).ToArray(), _themeButtons, i => Update(Result with { Colors = ClockTheme.All[i].Colors })));
        themes.Children.Add(_themeState);
        right.Children.Add(themes);
        foreach (var part in Enum.GetValues<Part>())
        {
            right.Children.Add(MakeRow(part));
        }

        right.Children.Add(SwatchGrid());
        body.Children.Add(right);

        Content = root;
        PreviewKeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                Close();
            }
        };
        Refresh();
    }

    /// <summary>The settings chosen so far; the pane keeps them if the window closes with OK.</summary>
    internal ClockSettings Result { get; private set; }

    /// <summary>True once OK is pressed. The window is not modal, so this stands in for DialogResult.</summary>
    internal bool Accepted { get; private set; }

    /// <summary>What each colour part is called in the window, and what it colours.</summary>
    internal static string Label(Part part) => part switch
    {
        Part.Background => "Background",
        Part.Primary => "Hands and rings",
        Part.Accent => "Seconds and accent",
        _ => "Text",
    };

    private static string Hint(Part part) => part switch
    {
        Part.Background => "Dial face, fill glass, behind the orbits",
        Part.Primary => "Hands, ticks, hour and minute rings, liquid",
        Part.Accent => "Second hand, seconds ring, orbit centre",
        _ => "Time, date and caption",
    };

    private void Update(ClockSettings settings)
    {
        Result = settings;
        Refresh();
    }

    /// <summary>Redraws the preview, the pane, and every control from <see cref="Result"/>.</summary>
    private void Refresh(bool updateHex = true)
    {
        _display.Apply(Result, highContrast: false);
        _display.Show(new DateTime(2026, 1, 1, 10, 8, 42));
        _preview(Result);

        _updating = true;
        Select(_faceButtons, (int)Result.Face);
        Select(_hourButtons, (int)Result.Hours);
        var theme = ClockTheme.Matching(Result.Colors);
        Select(_themeButtons, theme is null ? -1 : ClockTheme.All.ToList().IndexOf(theme));
        _themeState.Text = theme is null ? "Custom" : "";
        _seconds.IsChecked = Result.ShowSeconds;
        _date.IsChecked = Result.ShowDate;
        if (_caption.Text != Result.Caption)
        {
            _caption.Text = Result.Caption;
        }

        foreach (var (part, (row, swatch, hex)) in _rows)
        {
            var color = Get(part);
            row.Background = new SolidColorBrush(part == _selected ? RowSelected : Row);
            row.BorderBrush = new SolidColorBrush(part == _selected ? Periwinkle : Colors.Transparent);
            row.BorderThickness = new Thickness(part == _selected ? 1.5 : 0);
            swatch.Background = color.A == 0 ? NoneBrush() : new SolidColorBrush(color);
            if (updateHex || !hex.IsKeyboardFocusWithin)
            {
                hex.Text = ClockColors.ToHex(color);
            }
        }

        _updating = false;
    }

    private Color Get(Part part) => part switch
    {
        Part.Background => Result.Colors.Background,
        Part.Primary => Result.Colors.Primary,
        Part.Accent => Result.Colors.Accent,
        _ => Result.Colors.Text,
    };

    private void Set(Part part, Color color, bool updateHex)
    {
        var c = Result.Colors;
        Result = Result with
        {
            Colors = part switch
            {
                Part.Background => c with { Background = color },
                Part.Primary => c with { Primary = color },
                Part.Accent => c with { Accent = color },
                _ => c with { Text = color },
            },
        };
        Refresh(updateHex);
    }

    private UIElement MakeRow(Part part)
    {
        var swatch = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(11), BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromArgb(0x66, 0xFF, 0xFF, 0xFF)), Margin = new Thickness(0, 0, 12, 0) };
        var hex = new TextBox
        {
            Width = 96, Padding = new Thickness(6, 3, 6, 3), FontFamily = new FontFamily("Cascadia Mono, Consolas"), FontSize = 13, VerticalAlignment = VerticalAlignment.Center,
            Background = new SolidColorBrush(Night), Foreground = Brushes.White, BorderBrush = new SolidColorBrush(Hairline), CaretBrush = Brushes.White,
        };
        SetAutomationName(hex, $"{Label(part)} hex code");
        hex.GotKeyboardFocus += (_, _) => { _selected = part; Refresh(updateHex: false); };
        hex.TextChanged += (_, _) =>
        {
            if (!_updating && ClockColors.TryParseHex(hex.Text, out var color))
            {
                _selected = part;
                Set(part, color, updateHex: false);
            }
        };

        var words = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        words.Children.Add(new TextBlock { Text = Label(part) });
        words.Children.Add(new TextBlock { Text = Hint(part), FontSize = 11, Foreground = new SolidColorBrush(Secondary) });

        var grid = new DockPanel();
        DockPanel.SetDock(hex, Dock.Right);
        grid.Children.Add(hex);
        grid.Children.Add(swatch);
        grid.Children.Add(words);

        var row = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 6, 8, 6), Margin = new Thickness(0, 0, 0, 6), Child = grid, Cursor = Cursors.Hand };
        row.MouseLeftButtonDown += (_, _) => { _selected = part; Refresh(); };
        _rows[part] = (row, swatch, hex);
        return row;
    }

    private UIElement SwatchGrid()
    {
        var grid = new UniformGrid { Columns = 8, Margin = new Thickness(0, 6, 0, 0) };
        foreach (var (name, color) in Swatches)
        {
            var dot = new Border
            {
                Width = 26, Height = 26, Margin = new Thickness(4), CornerRadius = new CornerRadius(13),
                BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromArgb(0x66, 0xFF, 0xFF, 0xFF)),
                Background = color.A == 0 ? NoneBrush() : new SolidColorBrush(color),
            };
            var button = new Button { Content = dot, ToolTip = name, Padding = new Thickness(0), BorderThickness = new Thickness(0), Background = Brushes.Transparent, Cursor = Cursors.Hand };
            SetAutomationName(button, name);
            button.Click += (_, _) => Set(_selected, color, updateHex: true);
            grid.Children.Add(button);
        }

        return grid;
    }

    /// <summary>A row of buttons where one is the current choice (a segmented control).</summary>
    private static UIElement Segments(string[] labels, List<Button> buttons, Action<int> pick)
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal };
        for (var i = 0; i < labels.Length; i++)
        {
            var index = i;
            var button = new Button
            {
                Content = labels[i], Padding = new Thickness(14, 5, 14, 5), Margin = new Thickness(0, 0, 6, 0), MinHeight = 32,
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

    private CheckBox Check(string text, Action<bool> changed)
    {
        var box = new CheckBox { Content = text, Foreground = Brushes.White, Margin = new Thickness(0, 0, 24, 0), VerticalContentAlignment = VerticalAlignment.Center };
        box.Checked += (_, _) => { if (!_updating) { changed(true); } };
        box.Unchecked += (_, _) => { if (!_updating) { changed(false); } };
        return box;
    }

    private static TextBlock Heading(string text, bool first = false) => new()
    {
        Text = text, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(Secondary), FontSize = 12,
        Margin = new Thickness(0, first ? 0 : 16, 0, 6),
    };

    private UIElement Buttons()
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 20, 0, 0) };
        DockPanel.SetDock(panel, Dock.Bottom);

        var reset = MakeButton("Reset", primary: false);
        reset.ToolTip = "Back to the defaults: Digital, Orbit 3a";
        reset.Click += (_, _) => Update(ClockSettings.Default);
        var cancel = MakeButton("Cancel", primary: false);
        cancel.IsCancel = true;
        cancel.Click += (_, _) => Close();
        var ok = MakeButton("OK", primary: true);
        ok.IsDefault = true;
        ok.Click += (_, _) => { Accepted = true; Close(); };

        panel.Children.Add(reset);
        panel.Children.Add(cancel);
        panel.Children.Add(ok);
        return panel;
    }

    private static Button MakeButton(string text, bool primary) => new()
    {
        Content = text, MinWidth = 88, MinHeight = 32, Margin = new Thickness(8, 0, 0, 0), Padding = new Thickness(16, 4, 16, 4),
        Background = primary ? new SolidColorBrush(Periwinkle) : Brushes.Transparent,
        Foreground = primary ? new SolidColorBrush(Night) : Brushes.White,
        BorderBrush = primary ? Brushes.Transparent : new SolidColorBrush(Secondary),
        FontWeight = primary ? FontWeights.SemiBold : FontWeights.Normal,
        Cursor = Cursors.Hand,
    };

    /// <summary>"None": a white disc with a coral slash, the usual sign for no colour.</summary>
    private static Brush NoneBrush()
    {
        var group = new DrawingGroup();
        group.Children.Add(new GeometryDrawing(Brushes.White, null, new RectangleGeometry(new Rect(0, 0, 26, 26))));
        group.Children.Add(new GeometryDrawing(null, new Pen(new SolidColorBrush(Color.FromRgb(0xC1, 0x3A, 0x2B)), 2.5), new LineGeometry(new Point(4, 22), new Point(22, 4))));
        return new DrawingBrush(group) { Stretch = Stretch.Fill };
    }

    private static void SetAutomationName(DependencyObject element, string name) =>
        System.Windows.Automation.AutomationProperties.SetName(element, name);
}
