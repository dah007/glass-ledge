using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Threading;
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

        TimeText = new TextBlock { FontSize = 24, HorizontalAlignment = HorizontalAlignment.Center };
        PluginTheme.Bind(TimeText, TextBlock.ForegroundProperty, PluginTheme.Text);
        Children.Add(TimeText);

        DateText = new TextBlock { FontSize = 14, HorizontalAlignment = HorizontalAlignment.Center };
        PluginTheme.Bind(DateText, TextBlock.ForegroundProperty, PluginTheme.SecondaryText);
        Children.Add(DateText);

        Refresh();

        _timer = new DispatcherTimer { Interval = TimeSpan.FromMinutes(1) };
        _timer.Tick += (_, _) => Refresh();
        _timer.Start();
        context.Closed += (_, _) => _timer.Stop();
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
}
