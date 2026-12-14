using System.IO;
using System.Text.Json;

namespace GlassLedge.Plugins.DashGauge;

/// <summary>What one dial measures.</summary>
internal enum DashMetric
{
    /// <summary>CPU use across all cores, 0 to 100%.</summary>
    Cpu,

    /// <summary>Physical memory in use, 0 to 100%.</summary>
    Memory,
}

/// <summary>The dials' colouring: a night face like a car at dusk, or a white face.</summary>
internal enum DashFaceStyle
{
    /// <summary>Night faces, indigo bezels, periwinkle numbers.</summary>
    Dark,

    /// <summary>White faces, periwinkle bezels, indigo numbers.</summary>
    Light,
}

/// <summary>One pane's choices: what the big and small dials show, and the face colouring.</summary>
internal sealed record DashSettings(DashMetric Big, DashMetric Small, DashFaceStyle Face)
{
    /// <summary>CPU in the big dial, memory in the small one, night faces.</summary>
    internal static readonly DashSettings Default = new(DashMetric.Cpu, DashMetric.Memory, DashFaceStyle.Dark);

    /// <summary>At or above this percentage a reading turns coral; the scales' red-line starts here too.</summary>
    internal const double HotAt = 75;
}

/// <summary>
/// Saves each pane's <see cref="DashSettings"/> as a small JSON file named by the pane's id, in
/// %APPDATA%\GlassLedge\plugin-data\dash-gauge (GLASSLEDGE_SETTINGS_DIR moves it for tests). A missing or
/// unreadable file, or an unknown value in it, falls back to <see cref="DashSettings.Default"/>.
/// </summary>
internal sealed class DashStore(string directory)
{
    private sealed record Saved(string? Big, string? Small, string? Face);

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    internal string Directory { get; } = directory;

    internal static DashStore ForCurrentUser()
    {
        var root = Environment.GetEnvironmentVariable("GLASSLEDGE_SETTINGS_DIR");
        if (string.IsNullOrWhiteSpace(root))
        {
            root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GlassLedge");
        }

        return new DashStore(Path.Combine(root, "plugin-data", "dash-gauge"));
    }

    private string FileFor(Guid paneId) => Path.Combine(Directory, $"{paneId:N}.json");

    internal DashSettings Load(Guid paneId)
    {
        var d = DashSettings.Default;
        try
        {
            var saved = JsonSerializer.Deserialize<Saved>(File.ReadAllText(FileFor(paneId)));
            if (saved is not null)
            {
                return new DashSettings(Parse(saved.Big, d.Big), Parse(saved.Small, d.Small), Parse(saved.Face, d.Face));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // No file yet, or a damaged one: the defaults.
        }

        return d;
    }

    internal void Save(Guid paneId, DashSettings settings)
    {
        try
        {
            System.IO.Directory.CreateDirectory(Directory);
            var saved = new Saved(settings.Big.ToString(), settings.Small.ToString(), settings.Face.ToString());
            File.WriteAllText(FileFor(paneId), JsonSerializer.Serialize(saved, Json));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The choice still shows for this session; it just won't survive a restart.
        }
    }

    private static T Parse<T>(string? text, T fallback)
        where T : struct, Enum =>
        Enum.TryParse<T>(text, ignoreCase: true, out var value) && Enum.IsDefined(value) ? value : fallback;
}
