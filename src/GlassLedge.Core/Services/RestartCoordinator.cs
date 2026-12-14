namespace GlassLedge.Core.Services;

/// <summary>
/// Builds and parses the <c>--restart-wait=&lt;pid&gt;</c> command-line argument GlassLedge passes to itself
/// when it relaunches to apply a staged plugin update. Single-instance is enforced with a named
/// <c>Mutex</c>, so the new process must wait for the old one to fully exit (and release the mutex) before
/// it runs its own startup — otherwise it would just detect "already running" and quit immediately.
/// Has no WPF dependency, so it lives in Core and can be unit tested directly.
/// </summary>
public static class RestartCoordinator
{
    private const string WaitPidPrefix = "--restart-wait=";

    /// <summary>Builds the command-line arguments for a relaunch that should wait for <paramref name="waitForProcessId"/> to exit.</summary>
    public static string[] BuildRestartArgs(int waitForProcessId) => [$"{WaitPidPrefix}{waitForProcessId}"];

    /// <summary>
    /// Looks for a <c>--restart-wait=&lt;pid&gt;</c> argument among <paramref name="args"/>. Returns false, with
    /// <paramref name="pid"/> set to 0, when there's none or the value isn't a valid integer.
    /// </summary>
    public static bool TryParseWaitPid(string[] args, out int pid)
    {
        foreach (var arg in args)
        {
            if (arg.StartsWith(WaitPidPrefix, StringComparison.Ordinal))
            {
                return int.TryParse(arg[WaitPidPrefix.Length..], out pid);
            }
        }

        pid = 0;
        return false;
    }
}
