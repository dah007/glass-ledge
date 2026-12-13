using System.IO;
using System.Text.Json;
using System.Windows.Media;

namespace GlassLedge.Plugins.DialClock;

/// <summary>The four colours a person can pick for one Dial clock pane.</summary>
internal sealed record DialColors(Color Face, Color Ticks, Color Hands, Color Seconds)
{
    /// <summary>Orbit 3a: a see-through night face, white ticks and hands, a coral second hand.</summary>
    internal static readonly DialColors Default = new(
        Color.FromArgb(0x99, 0x13, 0x15, 0x3D), Colors.White, Colors.White, Color.FromRgb(0xFF, 0x6F, 0x5E));

    /// <summary>The minute ticks and the rim: the tick colour at under half strength, so the hour ticks lead.</summary>
    internal static Color Faint(Color c) => Color.FromArgb((byte)(c.A * 0.45), c.R, c.G, c.B);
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
/// %APPDATA%\GlassLedge\plugin-data\dial-clock (GLASSLEDGE_SETTINGS_DIR moves it for tests). A missing or
/// unreadable file just means the default colours.
/// </summary>
internal sealed class DialColorStore(string directory)
{
    private sealed record Saved(string Face, string Ticks, string Hands, string Seconds);

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    internal string Directory { get; } = directory;

    internal static DialColorStore ForCurrentUser()
    {
        var root = Environment.GetEnvironmentVariable("GLASSLEDGE_SETTINGS_DIR");
        if (string.IsNullOrWhiteSpace(root))
        {
            root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GlassLedge");
        }

        return new DialColorStore(Path.Combine(root, "plugin-data", "dial-clock"));
    }

    private string FileFor(Guid paneId) => Path.Combine(Directory, $"{paneId:N}.json");

    internal DialColors Load(Guid paneId)
    {
        try
        {
            var saved = JsonSerializer.Deserialize<Saved>(File.ReadAllText(FileFor(paneId)));
            if (saved is not null
                && DialColors.TryParseHex(saved.Face, out var f) && DialColors.TryParseHex(saved.Ticks, out var t)
                && DialColors.TryParseHex(saved.Hands, out var h) && DialColors.TryParseHex(saved.Seconds, out var s))
            {
                return new DialColors(f, t, h, s);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // No file yet, or a damaged one: fall back to the defaults below.
        }

        return DialColors.Default;
    }

    internal void Save(Guid paneId, DialColors colors)
    {
        try
        {
            System.IO.Directory.CreateDirectory(Directory);
            var saved = new Saved(DialColors.ToHex(colors.Face), DialColors.ToHex(colors.Ticks), DialColors.ToHex(colors.Hands), DialColors.ToHex(colors.Seconds));
            File.WriteAllText(FileFor(paneId), JsonSerializer.Serialize(saved, Json));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The colours still show for this session; they just won't survive a restart.
        }
    }
}
