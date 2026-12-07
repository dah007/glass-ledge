using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using GlassLedge.Core.Services;
using Microsoft.Win32;

namespace GlassLedge.App;

/// <summary>
/// Where .NET is installed on this machine, and getting a missing runtime. GlassLedge and its .NET plugins don't
/// carry .NET: they use the shared copy. <see cref="DotNetRuntimes"/> does the checking; this supplies the places to look.
/// </summary>
internal static class DotNetInstall
{
    /// <summary>
    /// The .NET install folders, in the order the .NET host itself searches them: <c>DOTNET_ROOT_X64</c>,
    /// <c>DOTNET_ROOT</c>, the location the installers record in the registry, then <c>Program Files\dotnet</c>.
    /// </summary>
    internal static IReadOnlyList<string> Roots()
    {
        var roots = new List<string?>
        {
            Environment.GetEnvironmentVariable("DOTNET_ROOT_X64"),
            Environment.GetEnvironmentVariable("DOTNET_ROOT"),
            RegisteredInstallLocation(),
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "dotnet"),
        };
        return roots
            .Where(root => !string.IsNullOrWhiteSpace(root))
            .Select(root => root!.Trim())
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();
    }

    /// <summary>
    /// Opens Microsoft's installer link for the runtime in the default browser, which downloads it. The installer
    /// is Microsoft's own, signed, and asks for administrator permission itself; GlassLedge doesn't run it.
    /// </summary>
    internal static void Download(DotNetFramework framework)
    {
        try
        {
            Process.Start(new ProcessStartInfo(framework.InstallerUri.AbsoluteUri) { UseShellExecute = true });
        }
        catch (Win32Exception)
        {
            // No default browser: nothing more to do; the notification already named the runtime.
        }
    }

    // The .NET installers write it to the 32-bit view, whatever the architecture.
    private static string? RegisteredInstallLocation()
    {
        try
        {
            using var key = RegistryKey.OpenBaseKey(RegistryHive.LocalMachine, RegistryView.Registry32)
                .OpenSubKey(@"SOFTWARE\dotnet\Setup\InstalledVersions\x64");
            return key?.GetValue("InstallLocation") as string;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
        {
            return null;
        }
    }
}
