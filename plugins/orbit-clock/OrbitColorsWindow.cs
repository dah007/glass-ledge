using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;

namespace GlassLedge.Plugins.OrbitClock;

/// <summary>
/// Picks the colour of each ring and of the centre. A live preview sits on the left; on the right, one row
/// per part (Seconds, Minutes, Hours, Center) with its swatch and hex code. Click a row to choose which part
/// to change, then click a swatch or type a hex code (#RRGGBB, or #AARRGGBB for see-through). The pane itself
/// previews every change too; Cancel puts the saved colours back. Built in code, in the Orbit 3a dark style,
/// so the plugin needs no XAML or resources from GlassLedge.
/// </summary>
internal sealed class OrbitColorsWindow : Window
{
    private static readonly Color Dusk = Color.FromRgb(0x1B, 0x1E, 0x36);
    private static readonly Color Row = Color.FromRgb(0x23, 0x27, 0x4A);
    private static readonly Color RowSelected = Color.FromRgb(0x2F, 0x34, 0x66);
    private static readonly Color Secondary = Color.FromRgb(0xB7, 0xBB, 0xD6);
    private static readonly Color Periwinkle = Color.FromRgb(0x94, 0x9F, 0xE3);
    private static readonly Color Night = Color.FromRgb(0x13, 0x15, 0x3D);

    /// <summary>The swatches: Orbit 3a first, then a few brights and neutrals, then "None" (see-through).</summary>
    internal static readonly (string Name, Color Color)[] Swatches =
    [
        ("Coral", Color.FromRgb(0xFF, 0x6F, 0x5E)), ("Deep coral", Color.FromRgb(0xC1, 0x3A, 0x2B)), ("Salmon", Color.FromRgb(0xFF, 0x9A, 0x8C)),
        ("Periwinkle", Color.FromRgb(0x94, 0x9F, 0xE3)), ("Indigo", Color.FromRgb(0x3A, 0x45, 0xA6)), ("Deep indigo", Color.FromRgb(0x2B, 0x30, 0x80)),
        ("Night", Color.FromRgb(0x13, 0x15, 0x3D)), ("Frost", Color.FromRgb(0xEE, 0xF0, 0xFB)), ("White", Color.FromRgb(0xFF, 0xFF, 0xFF)),
        ("Mint", Color.FromRgb(0x3C, 0xCF, 0x91)), ("Sky", Color.FromRgb(0x4C, 0xB3, 0xFF)), ("Amber", Color.FromRgb(0xFF, 0xB0, 0x20)),
        ("Lilac", Color.FromRgb(0xC7, 0xB6, 0xFF)), ("Teal", Color.FromRgb(0x0D, 0x94, 0x88)), ("Slate", Color.FromRgb(0x7A, 0x83, 0x94)),
        ("None", Color.FromArgb(0, 0, 0, 0)),
    ];

    private enum Part { Seconds, Minutes, Hours, Center }

    private readonly Action<OrbitColors> _preview;
    private readonly OrbitFace _face = new();
    private readonly Dictionary<Part, (Border Row, Border Swatch, TextBox Hex)> _rows = [];
    private Part _selected = Part.Seconds;
    private bool _updatingHex;

    internal OrbitColorsWindow(OrbitColors start, Action<OrbitColors> preview)
    {
        Result = start;
        _preview = preview;

        Title = "Orbit clock colors";
        SizeToContent = SizeToContent.WidthAndHeight;
        ResizeMode = ResizeMode.NoResize;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        ShowInTaskbar = true;
        Topmost = true;
        Background = new SolidColorBrush(Dusk);
        Foreground = Brushes.White;
        FontFamily = new FontFamily("Segoe UI Variable Text, Segoe UI");
        FontSize = 14;

        var root = new DockPanel { Margin = new Thickness(24) };
        root.Children.Add(Buttons());
        var body = new StackPanel { Orientation = Orientation.Horizontal };
        root.Children.Add(body);

        // Preview: the real face, at 2x, over a dark and light split so both kinds of wallpaper show.
        var previewBox = new Border
        {
            Width = 240, Height = 240, CornerRadius = new CornerRadius(16), Margin = new Thickness(0, 0, 24, 0),
            Background = new LinearGradientBrush(Color.FromRgb(0x2B, 0x30, 0x80), Color.FromRgb(0xC9, 0xCF, 0xF0), 45),
            Child = new Viewbox { Width = 208, Height = 208, Child = _face },
        };
        _face.ShowTime(new DateTime(2026, 1, 1, 10, 8, 42));
        body.Children.Add(previewBox);

        var right = new StackPanel { Width = 300 };
        right.Children.Add(new TextBlock { Text = "Pick a part, then a color", FontSize = 12, Foreground = new SolidColorBrush(Secondary), Margin = new Thickness(0, 0, 0, 8) });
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

    /// <summary>The colours chosen so far; the pane keeps them if the window closes with OK.</summary>
    internal OrbitColors Result { get; private set; }

    /// <summary>True once OK is pressed. The window is not modal, so this stands in for DialogResult.</summary>
    internal bool Accepted { get; private set; }

    private UIElement MakeRow(Part part)
    {
        var swatch = new Border { Width = 22, Height = 22, CornerRadius = new CornerRadius(11), BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromArgb(0x66, 0xFF, 0xFF, 0xFF)), Margin = new Thickness(0, 0, 12, 0) };
        var hex = new TextBox
        {
            Width = 96, Padding = new Thickness(6, 3, 6, 3), FontFamily = new FontFamily("Cascadia Mono, Consolas"), FontSize = 13,
            Background = new SolidColorBrush(Night), Foreground = Brushes.White, BorderBrush = new SolidColorBrush(Color.FromArgb(0x40, 0xFF, 0xFF, 0xFF)), CaretBrush = Brushes.White,
        };
        AutomationName(hex, $"{Label(part)} hex code");
        hex.GotKeyboardFocus += (_, _) => Select(part);
        hex.TextChanged += (_, _) =>
        {
            if (!_updatingHex && OrbitColors.TryParseHex(hex.Text, out var color))
            {
                Set(part, color, updateHex: false);
            }
        };

        var label = new TextBlock { Text = Label(part), VerticalAlignment = VerticalAlignment.Center };
        var grid = new DockPanel { LastChildFill = true };
        DockPanel.SetDock(hex, Dock.Right);
        grid.Children.Add(hex);
        grid.Children.Add(swatch);
        grid.Children.Add(label);

        var row = new Border { CornerRadius = new CornerRadius(8), Padding = new Thickness(12, 8, 8, 8), Margin = new Thickness(0, 0, 0, 6), Child = grid, Cursor = Cursors.Hand };
        row.MouseLeftButtonDown += (_, _) => Select(part);
        _rows[part] = (row, swatch, hex);
        return row;
    }

    private UIElement SwatchGrid()
    {
        var grid = new UniformGrid { Columns = 8, Margin = new Thickness(0, 8, 0, 0) };
        foreach (var (name, color) in Swatches)
        {
            var dot = new Border
            {
                Width = 26, Height = 26, Margin = new Thickness(4), CornerRadius = new CornerRadius(13),
                BorderThickness = new Thickness(1), BorderBrush = new SolidColorBrush(Color.FromArgb(0x66, 0xFF, 0xFF, 0xFF)),
                Background = color.A == 0 ? NoneBrush() : new SolidColorBrush(color),
            };
            var button = new Button { Content = dot, ToolTip = name, Padding = new Thickness(0), BorderThickness = new Thickness(0), Background = Brushes.Transparent, Cursor = Cursors.Hand };
            AutomationName(button, name);
            button.Click += (_, _) => Set(_selected, color, updateHex: true);
            grid.Children.Add(button);
        }

        return grid;
    }

    private UIElement Buttons()
    {
        var panel = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 20, 0, 0) };
        DockPanel.SetDock(panel, Dock.Bottom);

        var reset = MakeButton("Reset", primary: false);
        reset.Click += (_, _) => { Result = OrbitColors.Default; Refresh(); };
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

    private void Select(Part part)
    {
        _selected = part;
        Refresh();
    }

    private void Set(Part part, Color color, bool updateHex)
    {
        Result = part switch
        {
            Part.Seconds => Result with { Seconds = color },
            Part.Minutes => Result with { Minutes = color },
            Part.Hours => Result with { Hours = color },
            _ => Result with { Center = color },
        };
        Refresh(updateHex);
    }

    /// <summary>Redraws the preview, the rows and the pane itself from <see cref="Result"/>.</summary>
    private void Refresh(bool updateHex = true)
    {
        _face.Paint(Result);
        _preview(Result);
        foreach (var (part, (row, swatch, hex)) in _rows)
        {
            var color = Get(part);
            row.Background = new SolidColorBrush(part == _selected ? RowSelected : Row);
            row.BorderBrush = new SolidColorBrush(part == _selected ? Periwinkle : Colors.Transparent);
            row.BorderThickness = new Thickness(part == _selected ? 1.5 : 0);
            swatch.Background = color.A == 0 ? NoneBrush() : new SolidColorBrush(color);
            if (updateHex)
            {
                _updatingHex = true;
                hex.Text = OrbitColors.ToHex(color);
                _updatingHex = false;
            }
        }
    }

    private Color Get(Part part) => part switch
    {
        Part.Seconds => Result.Seconds,
        Part.Minutes => Result.Minutes,
        Part.Hours => Result.Hours,
        _ => Result.Center,
    };

    private static string Label(Part part) => part switch
    {
        Part.Seconds => "Seconds ring",
        Part.Minutes => "Minutes ring",
        Part.Hours => "Hours ring",
        _ => "Center",
    };

    /// <summary>"None": a white disc with a coral slash, the usual sign for no colour.</summary>
    private static Brush NoneBrush()
    {
        var group = new DrawingGroup();
        group.Children.Add(new GeometryDrawing(Brushes.White, null, new RectangleGeometry(new Rect(0, 0, 26, 26))));
        group.Children.Add(new GeometryDrawing(null, new Pen(new SolidColorBrush(Color.FromRgb(0xC1, 0x3A, 0x2B)), 2.5), new LineGeometry(new Point(4, 22), new Point(22, 4))));
        return new DrawingBrush(group) { Stretch = Stretch.Fill };
    }

    private static void AutomationName(DependencyObject element, string name) =>
        System.Windows.Automation.AutomationProperties.SetName(element, name);
}
