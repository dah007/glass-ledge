using System.Windows;

namespace GlassLedge.App;

/// <summary>
/// Warns that plugins run unsandboxed before one is installed from a zip. Shown modally: a
/// <c>true</c> result means "install", and <see cref="SuppressFutureWarnings"/> records the
/// "Don't show this again" choice for the caller to persist.
/// </summary>
internal partial class PluginInstallWarningWindow : Window
{
    /// <summary>True when the person ticked "Don't show this again" before clicking Install.</summary>
    internal bool SuppressFutureWarnings { get; private set; }

    internal PluginInstallWarningWindow() => InitializeComponent();

    private void Install_Click(object sender, RoutedEventArgs e)
    {
        SuppressFutureWarnings = DontShowAgainCheckBox.IsChecked == true;
        DialogResult = true;
    }
}
