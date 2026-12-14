using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Media;
using System.Windows.Shapes;
using GlassLedge.PluginApi;

namespace GlassLedge.Plugins.Weather;

/// <summary>
/// Builds the pane's contents for each size. Each size adds a layer to the one before:
/// Small is now (place, temperature, icon, condition, high and low); Medium adds the next five hours;
/// Large shows six hours and the next four days; Extra large adds feels-like, humidity, wind, rain chance and
/// sunset or sunrise, with seven hours and five days. All text uses GlassLedge's theme brushes.
/// </summary>
internal static class WeatherLayouts
{
    private static readonly Brush BarGradient = Freeze(new LinearGradientBrush(
        new GradientStopCollection { new(Color.FromRgb(0x4C, 0xB3, 0xFF), 0), new(Color.FromRgb(0x94, 0x9F, 0xE3), 0.5), new(Color.FromRgb(0xFF, 0x6F, 0x5E), 1) }, 0));

    internal static FrameworkElement Build(WidgetSize size, WeatherReport report, WeatherSettings settings, string place) => size switch
    {
        WidgetSize.Small => Small(report, place),
        WidgetSize.Large => Large(report, place),
        WidgetSize.ExtraLarge => ExtraLarge(report, settings, place),
        _ => Medium(report, place),
    };

    /// <summary>A message in the middle of the pane: no place chosen yet, loading, or what went wrong.</summary>
    internal static FrameworkElement Message(string title, string detail)
    {
        var panel = new StackPanel { VerticalAlignment = VerticalAlignment.Center, HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(8) };
        panel.Children.Add(Centered(WeatherIcon.Create("cloud-sun", 32, 1.8)));
        panel.Children.Add(Text(title, 13, FontWeights.SemiBold, margin: new Thickness(0, 8, 0, 2), center: true));
        panel.Children.Add(Text(detail, 11, secondary: true, center: true));
        return panel;
    }

    private static FrameworkElement Small(WeatherReport r, string place)
    {
        var grid = Rows(GridLength.Auto, Star(), GridLength.Auto, GridLength.Auto);
        Add(grid, 0, Place(place, 13));
        var middle = new DockPanel { VerticalAlignment = VerticalAlignment.Center };
        var icon = WeatherIcon.Create(Conditions.IconFor(r.Now.Condition, r.Now.IsNight), 40);
        DockPanel.SetDock(icon, Dock.Right);
        middle.Children.Add(icon);
        middle.Children.Add(Text(Conditions.Degrees(r.Now.Temperature), 44, FontWeights.Light));
        Add(grid, 1, middle);
        Add(grid, 2, Text(r.Now.Description, 12, FontWeights.SemiBold, trim: true));
        Add(grid, 3, HighLow(r, 11));
        return grid;
    }

    private static FrameworkElement Medium(WeatherReport r, string place)
    {
        var grid = Columns(new GridLength(118), Star());
        var left = Rows(GridLength.Auto, GridLength.Auto, Star(), GridLength.Auto, GridLength.Auto);
        Add(left, 0, Place(place, 13));
        Add(left, 1, Text(Conditions.Degrees(r.Now.Temperature), 42, FontWeights.Light));
        var condition = new StackPanel { Orientation = Orientation.Horizontal };
        condition.Children.Add(WeatherIcon.Create(Conditions.IconFor(r.Now.Condition, r.Now.IsNight), 15));
        condition.Children.Add(Text(r.Now.Description, 12, FontWeights.SemiBold, margin: new Thickness(5, 0, 0, 0), trim: true));
        Add(left, 3, condition);
        Add(left, 4, HighLow(r, 11));
        Grid.SetColumn(left, 0);
        grid.Children.Add(left);

        var right = new Border { BorderThickness = new Thickness(1, 0, 0, 0), Padding = new Thickness(10, 0, 0, 0), Child = Hours(r, 5) };
        PluginTheme.Bind(right, Border.BorderBrushProperty, PluginTheme.Border);
        Grid.SetColumn(right, 1);
        grid.Children.Add(right);
        return grid;
    }

    private static FrameworkElement Large(WeatherReport r, string place)
    {
        var stack = new DockPanel { LastChildFill = true };
        var top = Columns(Star(), GridLength.Auto);
        var left = new StackPanel();
        left.Children.Add(Place(place, 14));
        left.Children.Add(Text(Conditions.Degrees(r.Now.Temperature), 48, FontWeights.Light));
        top.Children.Add(left);
        var right = new StackPanel { HorizontalAlignment = HorizontalAlignment.Right };
        right.Children.Add(Right(WeatherIcon.Create(Conditions.IconFor(r.Now.Condition, r.Now.IsNight), 36)));
        right.Children.Add(Right(Text(r.Now.Description, 12, FontWeights.SemiBold, margin: new Thickness(0, 4, 0, 0))));
        right.Children.Add(Right(HighLow(r, 11)));
        Grid.SetColumn(right, 1);
        top.Children.Add(right);
        DockTop(stack, top);
        DockTop(stack, Ruled(Hours(r, 6), new Thickness(0, 10, 0, 8)));
        stack.Children.Add(Days(r, 4, 34));
        return stack;
    }

    private static FrameworkElement ExtraLarge(WeatherReport r, WeatherSettings settings, string place)
    {
        var stack = new DockPanel { LastChildFill = true };
        var top = Columns(GridLength.Auto, Star(), GridLength.Auto);
        var icon = WeatherIcon.Create(Conditions.IconFor(r.Now.Condition, r.Now.IsNight), 56, 1.6);
        icon.Margin = new Thickness(0, 0, 12, 0);
        top.Children.Add(icon);
        var middle = new StackPanel();
        middle.Children.Add(Place(place, 14));
        var line = new StackPanel { Orientation = Orientation.Horizontal };
        line.Children.Add(Text(Conditions.Degrees(r.Now.Temperature), 50, FontWeights.Light));
        line.Children.Add(Text(r.Now.Description, 13, FontWeights.SemiBold, margin: new Thickness(10, 0, 0, 10), trim: true, bottom: true));
        middle.Children.Add(line);
        var feels = r.Now.FeelsLike is { } f ? $"Feels like {Conditions.Degrees(f)}  ·  " : "";
        middle.Children.Add(Text(feels + HighLowText(r), 11, secondary: true));
        Grid.SetColumn(middle, 1);
        top.Children.Add(middle);
        var updated = Text($"Updated {Conditions.TimeLabel(r.FetchedAt.LocalDateTime)}", 10, secondary: true);
        Grid.SetColumn(updated, 2);
        top.Children.Add(updated);
        DockTop(stack, top);

        var chips = new UniformGrid { Rows = 1, Margin = new Thickness(0, 10, 0, 0) };
        chips.Children.Add(Chip("droplets", "Humidity", r.Now.Humidity is { } h ? $"{h}%" : "—"));
        chips.Children.Add(Chip("wind", "Wind", r.Now.WindSpeed is { } w ? $"{Math.Round(w):0} {settings.WindUnit} {r.Now.WindDirection}".Trim() : "—"));
        chips.Children.Add(Chip("umbrella", "Rain", r.Now.PrecipitationChance is { } p ? $"{p}%" : "—"));
        var (sunIcon, sunLabel, sunTime) = NextSun(r);
        chips.Children.Add(Chip(sunIcon, sunLabel, sunTime));
        DockTop(stack, chips);
        DockTop(stack, Ruled(Hours(r, 7), new Thickness(0, 10, 0, 6)));
        stack.Children.Add(Days(r, 5, 32));
        return stack;
    }

    /// <summary>
    /// The next sun event at the place: sunrise before dawn, sunset during the day, then sunrise again (today's
    /// time, as the best guess for tomorrow's). The National Weather Service doesn't report either: a dash.
    /// </summary>
    private static (string Icon, string Label, string Time) NextSun(WeatherReport r)
    {
        if (r.Sunrise is not { } rise || r.Sunset is not { } set)
        {
            return ("sunset", "Sunset", "—");
        }

        var now = r.Hours.FirstOrDefault()?.Time ?? DateTime.Now;
        return now >= rise && now < set
            ? ("sunset", "Sunset", Conditions.TimeLabel(set))
            : ("sunrise", "Sunrise", Conditions.TimeLabel(rise));
    }

    private static FrameworkElement Hours(WeatherReport r, int count)
    {
        var grid = new UniformGrid { Rows = 1, VerticalAlignment = VerticalAlignment.Center };
        foreach (var (hour, i) in r.Hours.Take(count).Select((h, i) => (h, i)))
        {
            var cell = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center };
            cell.Children.Add(Text(i == 0 ? "Now" : Conditions.HourLabel(hour.Time), 10, i == 0 ? FontWeights.Bold : FontWeights.Medium, secondary: true, center: true));
            cell.Children.Add(Centered(WeatherIcon.Create(Conditions.IconFor(hour.Condition, hour.IsNight), 22), new Thickness(0, 4, 0, 4)));
            cell.Children.Add(Text(Conditions.Degrees(hour.Temperature), 13, FontWeights.SemiBold, center: true));
            grid.Children.Add(cell);
        }

        return grid;
    }

    private static FrameworkElement Days(WeatherReport r, int count, double rowHeight)
    {
        var days = r.Days.Take(count).ToList();
        var panel = new StackPanel();
        if (days.Count == 0)
        {
            return panel;
        }

        var low = days.Min(d => d.Low);
        var high = days.Max(d => d.High);
        var today = r.Days[0].Date;
        foreach (var (day, i) in days.Select((d, i) => (d, i)))
        {
            var row = Columns(new GridLength(46), new GridLength(26), new GridLength(36), new GridLength(32), Star(), new GridLength(34));
            row.Height = rowHeight;
            AddAt(row, 0, Text(Conditions.DayLabel(day.Date, today), 13, FontWeights.SemiBold, middle: true));
            AddAt(row, 1, Centered(WeatherIcon.Create(Conditions.IconFor(day.Condition, false), 20)));
            if (day.PrecipitationChance is >= 20 and var chance)
            {
                var pct = Text($"{chance}%", 10, FontWeights.SemiBold, middle: true);
                pct.Foreground = new SolidColorBrush(Color.FromRgb(0x3C, 0x9C, 0xF0));
                pct.Margin = new Thickness(4, 0, 0, 0);
                AddAt(row, 2, pct);
            }

            AddAt(row, 3, Text(Conditions.Degrees(day.Low), 12, secondary: true, middle: true, right: true));
            AddAt(row, 4, TempBar(low, high, day.Low, day.High, i == 0 ? r.Now.Temperature : null));
            AddAt(row, 5, Text(Conditions.Degrees(day.High), 12, FontWeights.SemiBold, middle: true, right: true));
            var ruled = new Border { BorderThickness = new Thickness(0, 1, 0, 0), Child = row };
            PluginTheme.Bind(ruled, Border.BorderBrushProperty, PluginTheme.Border);
            panel.Children.Add(ruled);
        }

        return panel;
    }

    /// <summary>The week's range as a track; this day's low-to-high as a gradient on it; today's temperature as a dot.</summary>
    private static FrameworkElement TempBar(double weekLow, double weekHigh, double low, double high, double? now)
    {
        var span = Math.Max(1, weekHigh - weekLow);
        double At(double t) => Math.Clamp((t - weekLow) / span, 0, 1);
        var grid = new Grid { Height = 8, Margin = new Thickness(8, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
        var track = new Border { Height = 4, CornerRadius = new CornerRadius(2) };
        PluginTheme.Bind(track, Border.BackgroundProperty, PluginTheme.Tile);
        grid.Children.Add(track);

        var range = Columns(new GridLength(At(low), GridUnitType.Star), new GridLength(Math.Max(0.02, At(high) - At(low)), GridUnitType.Star), new GridLength(1 - At(high), GridUnitType.Star));
        AddAt(range, 1, new Border { Height = 4, CornerRadius = new CornerRadius(2), Background = BarGradient });
        grid.Children.Add(range);

        if (now is { } t)
        {
            var dot = Columns(new GridLength(At(t), GridUnitType.Star), GridLength.Auto, new GridLength(1 - At(t), GridUnitType.Star));
            var mark = new Ellipse { Width = 8, Height = 8, Fill = Brushes.White, StrokeThickness = 1.5, Margin = new Thickness(-4, 0, -4, 0) };
            PluginTheme.Bind(mark, Shape.StrokeProperty, PluginTheme.Text);
            AddAt(dot, 1, mark);
            grid.Children.Add(dot);
        }

        return grid;
    }

    private static FrameworkElement Chip(string icon, string label, string value)
    {
        var stack = new StackPanel();
        var head = new StackPanel { Orientation = Orientation.Horizontal };
        head.Children.Add(WeatherIcon.Create(icon, 11, 2.4));
        head.Children.Add(Text(label.ToUpperInvariant(), 9, FontWeights.SemiBold, secondary: true, margin: new Thickness(4, 0, 0, 0)));
        stack.Children.Add(head);
        stack.Children.Add(Text(value, 13, FontWeights.SemiBold, margin: new Thickness(0, 2, 0, 0), trim: true));
        var chip = new Border { CornerRadius = new CornerRadius(10), Padding = new Thickness(8, 6, 8, 6), Margin = new Thickness(0, 0, 6, 0), Child = stack };
        PluginTheme.Bind(chip, Border.BackgroundProperty, PluginTheme.Tile);
        return chip;
    }

    private static FrameworkElement Place(string place, double size)
    {
        var row = new StackPanel { Orientation = Orientation.Horizontal };
        row.Children.Add(Text(place, size, FontWeights.SemiBold, trim: true));
        row.Children.Add(WeatherIcon.Create("map-pin", size - 2, 2.4));
        ((FrameworkElement)row.Children[1]).Margin = new Thickness(4, 1, 0, 0);
        return row;
    }

    private static string HighLowText(WeatherReport r) =>
        r.Days.Count > 0 ? $"H:{Conditions.Degrees(r.Days[0].High)}  L:{Conditions.Degrees(r.Days[0].Low)}" : "";

    private static TextBlock HighLow(WeatherReport r, double size) => Text(HighLowText(r), size, secondary: true);

    private static TextBlock Text(string text, double size, FontWeight? weight = null, bool secondary = false, Thickness? margin = null,
        bool trim = false, bool center = false, bool middle = false, bool right = false, bool bottom = false)
    {
        var block = new TextBlock
        {
            Text = text,
            FontSize = size,
            FontWeight = weight ?? FontWeights.Normal,
            Margin = margin ?? new Thickness(0),
            TextTrimming = trim ? TextTrimming.CharacterEllipsis : TextTrimming.None,
            TextAlignment = center ? TextAlignment.Center : right ? TextAlignment.Right : TextAlignment.Left,
            HorizontalAlignment = center ? HorizontalAlignment.Center : right ? HorizontalAlignment.Right : HorizontalAlignment.Stretch,
            VerticalAlignment = middle ? VerticalAlignment.Center : bottom ? VerticalAlignment.Bottom : VerticalAlignment.Top,
        };
        PluginTheme.Bind(block, TextBlock.ForegroundProperty, secondary ? PluginTheme.SecondaryText : PluginTheme.Text);
        return block;
    }

    private static FrameworkElement Centered(FrameworkElement element, Thickness? margin = null)
    {
        element.HorizontalAlignment = HorizontalAlignment.Center;
        element.VerticalAlignment = VerticalAlignment.Center;
        element.Margin = margin ?? element.Margin;
        return element;
    }

    private static FrameworkElement Right(FrameworkElement element)
    {
        element.HorizontalAlignment = HorizontalAlignment.Right;
        return element;
    }

    private static FrameworkElement Ruled(FrameworkElement content, Thickness margin)
    {
        var border = new Border { BorderThickness = new Thickness(0, 1, 0, 0), Padding = new Thickness(0, 8, 0, 0), Margin = margin, Child = content };
        PluginTheme.Bind(border, Border.BorderBrushProperty, PluginTheme.Border);
        return border;
    }

    private static GridLength Star() => new(1, GridUnitType.Star);

    private static Grid Rows(params GridLength[] heights)
    {
        var grid = new Grid();
        foreach (var h in heights)
        {
            grid.RowDefinitions.Add(new RowDefinition { Height = h });
        }

        return grid;
    }

    private static Grid Columns(params GridLength[] widths)
    {
        var grid = new Grid();
        foreach (var w in widths)
        {
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = w });
        }

        return grid;
    }

    private static void Add(Grid grid, int row, UIElement element)
    {
        Grid.SetRow(element, row);
        grid.Children.Add(element);
    }

    private static void AddAt(Grid grid, int column, UIElement element)
    {
        Grid.SetColumn(element, column);
        grid.Children.Add(element);
    }

    private static void DockTop(DockPanel panel, UIElement element)
    {
        DockPanel.SetDock(element, Dock.Top);
        panel.Children.Add(element);
    }

    private static Brush Freeze(Brush brush)
    {
        brush.Freeze();
        return brush;
    }
}
