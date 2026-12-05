using GlassLedge.PluginSdk;

namespace GlassLedge.Plugins.SearchBox;

/// <summary>
/// The plugin's program: the file <c>plugin.json</c> names in <c>executable</c>.
/// <para>
/// GlassLedge starts one copy of it for every search box the person adds. Notice how little there is to do:
/// <see cref="PluginApp.Run"/> connects to GlassLedge's plugin API and opens a window with the glass look,
/// and GlassLedge itself still owns the Color and Glossy choices, the saved position, the layering and the
/// right-click menu. This program only supplies the contents.
/// </para>
/// </summary>
internal static class Program
{
    [STAThread]
    private static int Main() => PluginApp.Run(session => new SearchBoxView(session));
}
