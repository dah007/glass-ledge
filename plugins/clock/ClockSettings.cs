using System.Globalization;
using System.IO;
using System.Text.Json;
using System.Windows.Media;

namespace GlassLedge.Plugins.Clock;

/// <summary>The four ways the clock can look.</summary>
internal enum ClockFaceKind
{
    /// <summary>The time and date as text.</summary>
    Digital,

    /// <summary>Seconds, minutes and hours as three rings around a centre showing the time.</summary>
    Orbit,

    /// <summary>An analog face with ticks and hands.</summary>
    Dial,

    /// <summary>A glass that fills with the day, midnight to midnight.</summary>
    Fill,
}

/// <summary>12- or 24-hour time, or whatever Windows is set to.</summary>
internal enum HourFormat
{
    Windows,
    TwelveHour,
    TwentyFourHour,
}

/// <summary>
/// The four colours every face draws with. Each face maps them to its own parts: Background is the dial face,
/// the fill glass or the disc behind the orbits; Primary is the hands, ticks, hour and minute rings and the
/// liquid; Accent is the second hand, the seconds ring and the orbit's centre; Text is the time, date and caption.
/// </summary>
internal sealed record ClockColors(Color Background, Color Primary, Color Accent, Color Text)
{
    /// <summary>Text over a colour: night or white, whichever contrasts more. Mostly see-through counts as dark.</summary>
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
        const double nightLuminance = 0.0099;
        var againstWhite = 1.05 / (luminance + 0.05);
        var againstNight = (luminance + 0.05) / (nightLuminance + 0.05);
        return againstNight > againstWhite ? Night : Colors.White;
    }

    internal static readonly Color Night = Color.FromRgb(0x13, 0x15, 0x3D);

    /// <summary>A colour at a fraction of its own opacity (faint ticks, ring tracks, secondary text).</summary>
    internal static Color Faded(Color c, double strength) => Color.FromArgb((byte)(c.A * strength), c.R, c.G, c.B);

    internal static string ToHex(Color c) => c.A == 0xFF ? $"#{c.R:X2}{c.G:X2}{c.B:X2}" : $"#{c.A:X2}{c.R:X2}{c.G:X2}{c.B:X2}";

    /// <summary>Reads #RRGGBB or #AARRGGBB (the # optional).</summary>
    internal static bool TryParseHex(string? text, out Color color)
    {
        color = default;
        var hex = text?.Trim().TrimStart('#') ?? "";
        if ((hex.Length != 6 && hex.Length != 8) || !uint.TryParse(hex, NumberStyles.HexNumber, null, out var v))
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

/// <summary>A named set of colours to start from. The settings window can tweak any part afterwards.</summary>
internal sealed record ClockTheme(string Name, ClockColors Colors)
{
    /// <summary>Indigo, periwinkle and coral, on a see-through background.</summary>
    internal static readonly ClockTheme Orbit3a = new("Orbit 3a", new ClockColors(
        Color.FromArgb(0, 0, 0, 0), Color.FromRgb(0x94, 0x9F, 0xE3), Color.FromRgb(0xFF, 0x6F, 0x5E), System.Windows.Media.Colors.White));

    internal static readonly IReadOnlyList<ClockTheme> All = [Orbit3a];

    /// <summary>The theme whose colours these are exactly, or null when they've been changed ("Custom").</summary>
    internal static ClockTheme? Matching(ClockColors colors) => All.FirstOrDefault(theme => theme.Colors == colors);
}

/// <summary>Everything one Clock pane remembers.</summary>
internal sealed record ClockSettings(ClockFaceKind Face, string Caption, HourFormat Hours, bool ShowSeconds, bool ShowDate, ClockColors Colors)
{
    /// <summary>Digital time and date, like the Clock always was, in Orbit 3a.</summary>
    internal static readonly ClockSettings Default = new(ClockFaceKind.Digital, "", HourFormat.Windows, false, true, ClockTheme.Orbit3a.Colors);

    /// <summary>Whether to show 24-hour time: as chosen, or from the Windows short-time format.</summary>
    internal bool Uses24Hour => Hours switch
    {
        HourFormat.TwentyFourHour => true,
        HourFormat.TwelveHour => false,
        _ => CultureInfo.CurrentCulture.DateTimeFormat.ShortTimePattern.Contains('H', StringComparison.Ordinal),
    };

    /// <summary>Hours and minutes: "14:05" or "2:05".</summary>
    internal string HourMinute(DateTime time) => time.ToString(Uses24Hour ? "HH:mm" : "h:mm", CultureInfo.CurrentCulture);

    /// <summary>"AM"/"PM" (in the Windows language) for 12-hour time; empty for 24-hour.</summary>
    internal string AmPm(DateTime time) => Uses24Hour ? "" : time.ToString("tt", CultureInfo.CurrentCulture);

    /// <summary>A short date that fits under a square clock, e.g. "Sun, Dec 13".</summary>
    internal static string ShortDate(DateTime time) => time.ToString("ddd, MMM d", CultureInfo.CurrentCulture);
}

/// <summary>
/// Saves each pane's settings as a small JSON file named by the pane's id, in
/// %APPDATA%\GlassLedge\plugin-data\clock (GLASSLEDGE_SETTINGS_DIR moves it for tests). A brand-new pane gets
/// the defaults and that face is written immediately, so what each pane shows is always on disk rather than
/// implied by a constant that could change later; a pane GlassLedge moved over from the old Orbit clock or
/// Dial clock plugins keeps its face instead, and its colours if it had saved any, written the same way.
/// </summary>
internal sealed class ClockStore(string root)
{
    private sealed record Saved(string Face, string Caption, string Hours, bool ShowSeconds, bool ShowDate, string Background, string Primary, string Accent, string Text);

    private sealed record OldOrbit(string Seconds, string Minutes, string Hours, string Center);

    private sealed record OldDial(string Face, string Ticks, string Hands, string Seconds);

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    /// <summary>The plugin-data folder that holds every plugin's own folder.</summary>
    internal string Root { get; } = root;

    internal static ClockStore ForCurrentUser()
    {
        var settingsDir = Environment.GetEnvironmentVariable("GLASSLEDGE_SETTINGS_DIR");
        if (string.IsNullOrWhiteSpace(settingsDir))
        {
            settingsDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GlassLedge");
        }

        return new ClockStore(Path.Combine(settingsDir, "plugin-data"));
    }

    private string FileFor(string pluginId, Guid paneId) => Path.Combine(Root, pluginId, $"{paneId:N}.json");

    /// <summary>The pane's settings; for a pane moved from an old clock plugin, its old face and colours.</summary>
    internal ClockSettings Load(Guid paneId, string? previousPluginId = null)
    {
        var saved = Read<Saved>(FileFor("clock", paneId));
        if (saved is not null
            && Enum.TryParse<ClockFaceKind>(saved.Face, out var face) && Enum.IsDefined(face)
            && Enum.TryParse<HourFormat>(saved.Hours, out var hours) && Enum.IsDefined(hours)
            && ClockColors.TryParseHex(saved.Background, out var b) && ClockColors.TryParseHex(saved.Primary, out var p)
            && ClockColors.TryParseHex(saved.Accent, out var a) && ClockColors.TryParseHex(saved.Text, out var t))
        {
            return new ClockSettings(face, saved.Caption ?? "", hours, saved.ShowSeconds, saved.ShowDate, new ClockColors(b, p, a, t));
        }

        var moved = FromOldPlugin(paneId, previousPluginId);
        if (moved is not null)
        {
            Save(paneId, moved); // from now on the pane's settings are the Clock's own
            return moved;
        }

        Save(paneId, ClockSettings.Default); // record the new pane's face now, not just while it's only in memory
        return ClockSettings.Default;
    }

    internal void Save(Guid paneId, ClockSettings settings)
    {
        try
        {
            var file = FileFor("clock", paneId);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            var c = settings.Colors;
            var saved = new Saved(settings.Face.ToString(), settings.Caption, settings.Hours.ToString(), settings.ShowSeconds, settings.ShowDate,
                ClockColors.ToHex(c.Background), ClockColors.ToHex(c.Primary), ClockColors.ToHex(c.Accent), ClockColors.ToHex(c.Text));
            File.WriteAllText(file, JsonSerializer.Serialize(saved, Json));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The settings still show for this session; they just won't survive a restart.
        }
    }

    /// <summary>Settings for a pane GlassLedge moved over from Orbit clock or Dial clock, or null.</summary>
    private ClockSettings? FromOldPlugin(Guid paneId, string? previousPluginId)
    {
        var theme = ClockTheme.Orbit3a.Colors;
        switch (previousPluginId)
        {
            case "orbit-clock":
            {
                var colors = theme;
                if (Read<OldOrbit>(FileFor("orbit-clock", paneId)) is { } old
                    && ClockColors.TryParseHex(old.Minutes, out var minutes) && ClockColors.TryParseHex(old.Seconds, out var seconds))
                {
                    colors = colors with { Primary = minutes, Accent = seconds };
                }

                return ClockSettings.Default with { Face = ClockFaceKind.Orbit, ShowSeconds = true, ShowDate = false, Colors = colors };
            }

            case "dial-clock":
            {
                // The old Dial clock had a see-through night face by default.
                var colors = theme with { Background = Color.FromArgb(0x99, 0x13, 0x15, 0x3D) };
                if (Read<OldDial>(FileFor("dial-clock", paneId)) is { } old
                    && ClockColors.TryParseHex(old.Face, out var face) && ClockColors.TryParseHex(old.Hands, out var hands)
                    && ClockColors.TryParseHex(old.Seconds, out var seconds))
                {
                    colors = colors with { Background = face, Primary = hands, Accent = seconds };
                }

                return ClockSettings.Default with { Face = ClockFaceKind.Dial, ShowSeconds = true, ShowDate = false, Colors = colors };
            }

            default:
                return null;
        }
    }

    private static T? Read<T>(string file)
        where T : class
    {
        try
        {
            return File.Exists(file) ? JsonSerializer.Deserialize<T>(File.ReadAllText(file)) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null; // a damaged file just means the defaults
        }
    }
}
