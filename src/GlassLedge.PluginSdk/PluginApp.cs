using System.Windows;

namespace GlassLedge.PluginSdk;

/// <summary>
/// Runs a .NET plugin widget. A plugin's whole <c>Main</c> can be one line:
/// <code>
/// [STAThread]
/// static int Main() => PluginApp.Run(session => new MyView(session));
/// </code>
/// It connects to GlassLedge (using what GlassLedge put in the environment when it started the program), opens
/// a <see cref="GlassWidgetWindow"/> holding your contents, and runs until GlassLedge closes the widget.
/// </summary>
public static class PluginApp
{
    /// <summary>The program was started by hand rather than by GlassLedge.</summary>
    public const int ExitNotStartedByGlassLedge = 2;

    /// <summary>GlassLedge couldn't be reached, or refused the widget.</summary>
    public const int ExitCouldNotConnect = 3;

    /// <summary>
    /// Connects, shows the widget and runs the UI until the widget is closed. Must be called on an STA thread
    /// (mark <c>Main</c> with <c>[STAThread]</c>).
    /// </summary>
    /// <param name="createBody">Builds the widget's contents. Called once, on the UI thread.</param>
    /// <returns>The process exit code: 0 when GlassLedge closed the widget normally.</returns>
    public static int Run(Func<IWidgetSession, FrameworkElement> createBody)
    {
        ArgumentNullException.ThrowIfNull(createBody);

        var client = GlassLedgeClient.FromEnvironment();
        if (client is null)
        {
            MessageBox.Show(
                "This is a GlassLedge plugin. Turn on Preferences > Allow plugins in GlassLedge, then use Add plugin widget.",
                "GlassLedge plugin",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
            return ExitNotStartedByGlassLedge;
        }

        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        var exitCode = 0;
        WidgetSession? session = null;

        app.Startup += async (_, _) =>
        {
            try
            {
                session = await WidgetSession.ConnectAsync(client, app.Dispatcher);
                var window = new GlassWidgetWindow(session);
                window.SetBody(createBody(session));
                await window.StartAsync();
            }
            catch (Exception ex)
            {
                // Nothing to show this on: GlassLedge sees the exit code and the error on standard error.
                Console.Error.WriteLine($"Couldn't start the widget: {ex.Message}");
                exitCode = ExitCouldNotConnect;
                app.Shutdown(exitCode);
            }
        };

        var result = app.Run();
        session?.Dispose();
        return exitCode != 0 ? exitCode : result;
    }
}
