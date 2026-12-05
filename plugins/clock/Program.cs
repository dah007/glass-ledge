using GlassLedge.PluginSdk;

namespace GlassLedge.Plugins.Clock;

/// <summary>
/// The plugin's program. GlassLedge starts one copy per Clock widget; <see cref="PluginApp.Run"/> connects to
/// GlassLedge's plugin API, opens the glass window and puts a <see cref="ClockView"/> in it.
/// </summary>
internal static class Program
{
    [STAThread]
    private static int Main() => PluginApp.Run(session => new ClockView(session));
}
