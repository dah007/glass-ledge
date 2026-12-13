using System.IO;
using System.Text.Json;
using System.Windows.Media;

namespace GlassLedge.Plugins.OrbitClock;

/// <summary>The four colours a person can pick for one Orbit clock pane: the three rings and the centre.</summary>
internal sealed record OrbitColors(Color Seconds, Color Minutes, Color Hours, Color Center)
{
    /// <summary>Orbit 3a: coral seconds and centre, periwinkle minutes and hours.</summary>
    internal static readonly OrbitColors Default = new(
        Color.FromRgb(0xFF, 0x6F, 0x5E), Color.FromRgb(0x94, 0x9F, 0xE3), Color.FromRgb(0x94, 0x9F, 0xE3), Color.FromRgb(0xFF, 0x6F, 0x5E));

    /// <summary>The colour of a ring's faint track: the ring's own colour at a quarter strength.</summary>
    internal static Color TrackFor(Color ring) => Color.FromArgb((byte)(ring.A / 4), ring.R, ring.G, ring.B);

    /// <summary>
    /// The time text on the centre: night or white, whichever contrasts more with the centre (night on coral, white on indigo). A centre
    /// that is mostly see-through counts as dark, since the text then sits on the wallpaper with a shadow.
    /// </summary>
    internal static Color TextOn(Color center)
    {
        if (center.A < 0x80)
        {
            return Colors.White;
        }

        static double Channel(byte c)
        {
            var v = c / 255.0;
            return v <= 0.03928 ? v / 12.92 : Math.Pow((v + 0.055) / 1.055, 2.4);
        }

        var luminance = 0.2126 * Channel(center.R) + 0.7152 * Channel(center.G) + 0.0722 * Channel(center.B);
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
/// Saves each pane's colours as a small JSON file named by the pane's id, in
/// %APPDATA%\GlassLedge\plugin-data\orbit-clock (beside GlassLedge's settings, which GLASSLEDGE_SETTINGS_DIR
/// moves for tests). A missing or unreadable file just means the default colours.
/// </summary>
internal sealed class OrbitColorStore(string directory)
{
    private sealed record Saved(string Seconds, string Minutes, string Hours, string Center);

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    internal string Directory { get; } = directory;

    internal static OrbitColorStore ForCurrentUser()
    {
        var root = Environment.GetEnvironmentVariable("GLASSLEDGE_SETTINGS_DIR");
        if (string.IsNullOrWhiteSpace(root))
        {
            root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GlassLedge");
        }

        return new OrbitColorStore(Path.Combine(root, "plugin-data", "orbit-clock"));
    }

    private string FileFor(Guid paneId) => Path.Combine(Directory, $"{paneId:N}.json");

    internal OrbitColors Load(Guid paneId)
    {
        try
        {
            var saved = JsonSerializer.Deserialize<Saved>(File.ReadAllText(FileFor(paneId)));
            if (saved is not null
                && OrbitColors.TryParseHex(saved.Seconds, out var s) && OrbitColors.TryParseHex(saved.Minutes, out var m)
                && OrbitColors.TryParseHex(saved.Hours, out var h) && OrbitColors.TryParseHex(saved.Center, out var c))
            {
                return new OrbitColors(s, m, h, c);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // No file yet, or a damaged one: fall back to the defaults below.
        }

        return OrbitColors.Default;
    }

    internal void Save(Guid paneId, OrbitColors colors)
    {
        try
        {
            System.IO.Directory.CreateDirectory(Directory);
            var saved = new Saved(OrbitColors.ToHex(colors.Seconds), OrbitColors.ToHex(colors.Minutes), OrbitColors.ToHex(colors.Hours), OrbitColors.ToHex(colors.Center));
            File.WriteAllText(FileFor(paneId), JsonSerializer.Serialize(saved, Json));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The colours still show for this session; they just won't survive a restart.
        }
    }
}
