using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
using GlassLedge.Core.Models;
using GlassLedge.PluginApi;

namespace GlassLedge.Plugins.Clock;

/// <summary>
/// The time and date, stacked and centred. Ships with <c>chrome: "none"</c> in plugin.json, so GlassLedge
/// draws no card around it outside Windows High Contrast — see docs/plugins/manifest.md. The drop shadow
/// behind the text is what keeps it readable over a light wallpaper with no card behind it, the same reason
/// a desktop icon's caption has one.
/// </summary>
internal sealed class ClockView : StackPanel
{
    private readonly DispatcherTimer _timer;

    internal ClockView(IWidgetContext context)
    {
        ArgumentNullException.ThrowIfNull(context);

        HorizontalAlignment = HorizontalAlignment.Center;
        VerticalAlignment = VerticalAlignment.Center;
        Effect = new DropShadowEffect { Color = Colors.Black, Opacity = 0.6, BlurRadius = 6, ShadowDepth = 1 };

        TimeText = new TextBlock { HorizontalAlignment = HorizontalAlignment.Center };
        PluginTheme.Bind(TimeText, TextBlock.ForegroundProperty, PluginTheme.Text);
        Children.Add(TimeText);

        DateText = new TextBlock { HorizontalAlignment = HorizontalAlignment.Center };
        PluginTheme.Bind(DateText, TextBlock.ForegroundProperty, PluginTheme.SecondaryText);
        Children.Add(DateText);

        ApplyFontSizes(context.Size);
        Refresh();

        _timer = new DispatcherTimer { Interval = TimeUntilNextMinute(DateTime.Now) };
        _timer.Tick += (_, _) => Tick();
        _timer.Start();
        context.Closed += (_, _) => _timer.Stop();
        context.SizeChanged += (_, _) => ApplyFontSizes(context.Size);
    }

    internal TextBlock TimeText { get; }

    internal TextBlock DateText { get; }

    internal DispatcherTimer Timer => _timer;

    /// <summary>Re-reads the current time and date. Called on every tick, and once up front.</summary>
    internal void Refresh()
    {
        var now = DateTime.Now;
        TimeText.Text = now.ToString("t");
        DateText.Text = now.ToString("d");
        AutomationProperties.SetName(this, $"Clock, {TimeText.Text}, {DateText.Text}");
    }

    /// <summary>
    /// Refreshes, then re-aims the timer at the next minute boundary. A fixed one-minute interval would
    /// drift by however many seconds were left on the clock when the widget was created (and again after
    /// any delay, such as the machine sleeping), showing the previous minute for up to 59 seconds. Re-aiming
    /// on every tick keeps it aligned regardless of how it got here.
    /// </summary>
    private void Tick()
    {
        Refresh();
        _timer.Interval = TimeUntilNextMinute(DateTime.Now);
    }

    /// <summary>The gap from <paramref name="now"/> to the next minute boundary.</summary>
    internal static TimeSpan TimeUntilNextMinute(DateTime now) =>
        TimeSpan.FromSeconds(60 - (now.Second + now.Millisecond / 1000.0));

    /// <summary>Sets the time/date font sizes for the given size tier, falling back to Medium when null.</summary>
    private void ApplyFontSizes(WidgetSize? size)
    {
        var (time, date) = FontSizesFor(size ?? WidgetSize.Medium);
        TimeText.FontSize = time;
        DateText.FontSize = date;
    }

    /// <summary>The time/date font sizes for each widget size tier. Tune here, alongside plugin.json's "sizes".</summary>
    internal static (double Time, double Date) FontSizesFor(WidgetSize size) => size switch
    {
        WidgetSize.Small => (60, 24),
        WidgetSize.Medium => (120, 48),
        WidgetSize.Large => (160, 64),
        WidgetSize.ExtraLarge => (200, 80),
        _ => throw new ArgumentOutOfRangeException(nameof(size), size, "Unknown widget size."),
    };
}
