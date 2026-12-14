using System.IO;
using System.Text.Json;
using System.Windows.Media;

namespace GlassLedge.Plugins.FillGauge;

/// <summary>What one pane measures.</summary>
internal enum FillMetric
{
    /// <summary>CPU use across all cores, 0 to 100%.</summary>
    Cpu,

    /// <summary>Physical memory in use, 0 to 100%.</summary>
    Memory,

    /// <summary>The first ACPI thermal zone's reading, in Celsius, or unavailable on many PCs.</summary>
    Temperature,
}

/// <summary>The three colours a person can pick for one pane: the liquid, the liquid at 75% and up, and the glass.</summary>
internal sealed record FillColors(Color Liquid, Color Hot, Color Face)
{
    /// <summary>Orbit 3a: periwinkle liquid, coral when hot, a see-through night glass.</summary>
    internal static readonly FillColors Default = new(
        Color.FromRgb(0x94, 0x9F, 0xE3), Color.FromRgb(0xFF, 0x6F, 0x5E), Color.FromArgb(0x99, 0x13, 0x15, 0x3D));

    /// <summary>At or above this percentage the liquid switches to <see cref="Hot"/>, so a busy CPU stands out.</summary>
    internal const double HotAt = 75;

    /// <summary>
    /// Text over a colour: night or white, whichever contrasts more (night on coral, white on indigo). A colour
    /// that is mostly see-through counts as dark, since the text then sits on the wallpaper with a shadow.
    /// </summary>
    internal static Color TextOn(Color background)
    {
        if (background.A < 0x80)
        {
            return Colors.White;
        }

        static double Channel(byte c)
        {
            var v = c / 255.0;
            return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        }

        var luminance = 0.2126 * Channel(background.R) + 0.7152 * Channel(background.G) + 0.0722 * Channel(background.B);
        // Whichever of night and white contrasts more (WCAG ratio). Night's own luminance is about 0.0099.
        const double nightLuminance = 0.0099;
        var againstWhite = 1.05 / (luminance + 0.05);
        var againstNight = (luminance + 0.05) / (nightLuminance + 0.05);
        return againstNight > againstWhite ? Color.FromRgb(0x13, 0x15, 0x3D) : Colors.White;
    }

    internal static string ToHex(Color c) => c.A == 0xFF ? $"#{c.R:X2}{c.G:X2}{c.B:X2}" : $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";

    /// <summary>Reads #RRGGBB or #AARRGGBB (the # optional).</summary>
    internal static bool TryParseHex(string? text, out Color color)
    {
        color = default;
        var hex = text?.Trim().TrimStart('#') ?? "";
        if ((hex.Length != 6 && hex.Length != 8) || !uint.TryParse(hex, System.Globalization.NumberStyles.HexNumber, null, out var v))
        {
            return false;
        }

        if (hex.Length == 6)
        {
            v |= 0xFF000000;
        }

        color = Color.FromArgb((byte)(v >> 24), (byte)(v >> 16), (byte)(v >> 8), (byte)v);
        return true;
    }
}

/// <summary>
/// Saves each pane's metric and colours as a small JSON file named by the pane's id, in
/// %APPDATA%\GlassLedge\plugin-data\fill-gauge (GLASSLEDGE_SETTINGS_DIR moves it for tests). A missing or
/// unreadable file just means CPU in the default colours.
/// </summary>
internal sealed class FillStore(string directory)
{
    private sealed record Saved(string Metric, string Liquid, string Hot, string Face);

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    internal string Directory { get; } = directory;

    internal static FillStore ForCurrentUser()
    {
        var root = Environment.GetEnvironmentVariable("GLASSLEDGE_SETTINGS_DIR");
        if (string.IsNullOrWhiteSpace(root))
        {
            root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GlassLedge");
        }

        return new FillStore(Path.Combine(root, "plugin-data", "fill-gauge"));
    }

    private string FileFor(Guid paneId) => Path.Combine(Directory, $"{paneId:N}.json");

    internal (FillMetric Metric, FillColors Colors) Load(Guid paneId)
    {
        try
        {
            var saved = JsonSerializer.Deserialize<Saved>(File.ReadAllText(FileFor(paneId)));
            if (saved is not null
                && FillColors.TryParseHex(saved.Liquid, out var l) && FillColors.TryParseHex(saved.Hot, out var h)
                && FillColors.TryParseHex(saved.Face, out var f))
            {
                // A pane saved on "TimeOfDay" (now the Clock's Fill face) keeps its colours and shows CPU.
                var metric = Enum.TryParse<FillMetric>(saved.Metric, out var m) && Enum.IsDefined(m) ? m : FillMetric.Cpu;
                return (metric, new FillColors(l, h, f));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // No file yet, or a damaged one: fall back to the defaults below.
        }

        return (FillMetric.Cpu, FillColors.Default);
    }

    internal void Save(Guid paneId, FillMetric metric, FillColors colors)
    {
        try
        {
            System.IO.Directory.CreateDirectory(Directory);
            var saved = new Saved(metric.ToString(), FillColors.ToHex(colors.Liquid), FillColors.ToHex(colors.Hot), FillColors.ToHex(colors.Face));
            File.WriteAllText(FileFor(paneId), JsonSerializer.Serialize(saved, Json));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The choice still shows for this session; it just won't survive a restart.
        }
    }
}
