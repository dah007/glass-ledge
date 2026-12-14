using System.Runtime.InteropServices;

namespace GlassLedge.Plugins.DashGauge;

/// <summary>
/// Reads CPU and memory use straight from Windows (GetSystemTimes and GlobalMemoryStatusEx) with no extra
/// packages and no elevated rights. CPU use is the share of time not idle since the previous reading, so
/// the first reading after the pane opens is 0 until a second one has been taken. (The same code as
/// plugins/fill-gauge; plugins are separate assemblies and can't share it.)
/// </summary>
internal sealed class SystemReadings
{
    private ulong _lastIdle;
    private ulong _lastTotal;

    internal SystemReadings() => Cpu();

    /// <summary>CPU use across all cores since the last call, 0 to 100.</summary>
    internal double Cpu()
    {
        if (!GetSystemTimes(out var idleTime, out var kernelTime, out var userTime))
        {
            return 0;
        }

        var idle = ToUInt64(idleTime);
        var total = ToUInt64(kernelTime) + ToUInt64(userTime); // kernel time includes idle time
        var usage = CpuBetween(_lastIdle, _lastTotal, idle, total);
        _lastIdle = idle;
        _lastTotal = total;
        return usage;
    }

    /// <summary>The CPU use between two GetSystemTimes samples, 0 to 100 (0 when no time has passed).</summary>
    internal static double CpuBetween(ulong idle0, ulong total0, ulong idle1, ulong total1)
    {
        if (total1 <= total0 || idle1 < idle0)
        {
            return 0;
        }

        var busy = 1.0 - (double)(idle1 - idle0) / (total1 - total0);
        return Math.Clamp(busy * 100, 0, 100);
    }

    /// <summary>Physical memory in use, 0 to 100.</summary>
    internal static double Memory()
    {
        var status = new MemoryStatusEx { Length = (uint)Marshal.SizeOf<MemoryStatusEx>() };
        return GlobalMemoryStatusEx(ref status) ? status.MemoryLoad : 0;
    }

    private static ulong ToUInt64(FileTime time) => ((ulong)time.High << 32) | time.Low;

    [StructLayout(LayoutKind.Sequential)]
    private struct FileTime
    {
        public uint Low;
        public uint High;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct MemoryStatusEx
    {
        public uint Length;
        public uint MemoryLoad;
        public ulong TotalPhys;
        public ulong AvailPhys;
        public ulong TotalPageFile;
        public ulong AvailPageFile;
        public ulong TotalVirtual;
        public ulong AvailVirtual;
        public ulong AvailExtendedVirtual;
    }

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GetSystemTimes(out FileTime idleTime, out FileTime kernelTime, out FileTime userTime);

    [DllImport("kernel32.dll", SetLastError = true)]
    private static extern bool GlobalMemoryStatusEx(ref MemoryStatusEx buffer);
}
