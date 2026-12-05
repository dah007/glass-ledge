using System.Runtime.InteropServices;

namespace GlassLedge.PluginSdk;

internal static partial class NativeMethods
{
    internal const int GwlExStyle = -20;
    internal const long WsExNoActivate = 0x08000000;

    /// <summary>Lets any process (here: GlassLedge) bring its window to the foreground, for the next input event.</summary>
    internal const int AsfwAny = -1;

    [LibraryImport("user32.dll", EntryPoint = "GetWindowLongPtrW")]
    internal static partial IntPtr GetWindowLongPtr(IntPtr hWnd, int nIndex);

    [LibraryImport("user32.dll", EntryPoint = "SetWindowLongPtrW")]
    internal static partial IntPtr SetWindowLongPtr(IntPtr hWnd, int nIndex, IntPtr dwNewLong);

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool SetForegroundWindow(IntPtr hWnd);

    [LibraryImport("user32.dll")]
    internal static partial IntPtr GetForegroundWindow();

    [LibraryImport("user32.dll")]
    [return: MarshalAs(UnmanagedType.Bool)]
    internal static partial bool AllowSetForegroundWindow(int dwProcessId);

    /// <summary>Turns the no-activate style on or off, so the window can take keyboard focus while someone types.</summary>
    internal static void SetActivatable(IntPtr hwnd, bool activatable)
    {
        if (hwnd == IntPtr.Zero)
        {
            return;
        }

        var exStyle = GetWindowLongPtr(hwnd, GwlExStyle).ToInt64();
        exStyle = activatable ? exStyle & ~WsExNoActivate : exStyle | WsExNoActivate;
        SetWindowLongPtr(hwnd, GwlExStyle, new IntPtr(exStyle));
    }
}
