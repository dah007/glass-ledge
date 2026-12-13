using System.IO;
using System.Text.Json;

namespace GlassLedge.Plugins.SearchBox;

/// <summary>Everything one Search box pane remembers: which search engine it sends queries to.</summary>
internal sealed record SearchBoxSettings(SearchProvider Provider)
{
    /// <summary>DuckDuckGo, the box's original (and only) engine before "Search with" existed.</summary>
    internal static readonly SearchBoxSettings Default = new(SearchProvider.DuckDuckGo);
}

/// <summary>
/// Saves each pane's chosen provider as its own small JSON file, named by the pane's id, in
/// %APPDATA%\GlassLedge\plugin-data\search-box (GLASSLEDGE_SETTINGS_DIR moves it for tests). A pane with no
/// file gets <see cref="SearchBoxSettings.Default"/>.
/// </summary>
internal sealed class SearchBoxStore(string root)
{
    private sealed record Saved(string Provider);

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    /// <summary>The plugin-data folder that holds every plugin's own folder.</summary>
    internal string Root { get; } = root;

    internal static SearchBoxStore ForCurrentUser()
    {
        var settingsDir = Environment.GetEnvironmentVariable("GLASSLEDGE_SETTINGS_DIR");
        if (string.IsNullOrWhiteSpace(settingsDir))
        {
            settingsDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GlassLedge");
        }

        return new SearchBoxStore(Path.Combine(settingsDir, "plugin-data"));
    }

    private string FileFor(Guid paneId) => Path.Combine(Root, "search-box", $"{paneId:N}.json");

    /// <summary>The pane's saved settings, or <see cref="SearchBoxSettings.Default"/> if it has none yet.</summary>
    internal SearchBoxSettings Load(Guid paneId)
    {
        var saved = Read(FileFor(paneId));
        if (saved is not null && Enum.TryParse<SearchProvider>(saved.Provider, out var provider) && Enum.IsDefined(provider))
        {
            return new SearchBoxSettings(provider);
        }

        return SearchBoxSettings.Default;
    }

    internal void Save(Guid paneId, SearchBoxSettings settings)
    {
        try
        {
            var file = FileFor(paneId);
            Directory.CreateDirectory(Path.GetDirectoryName(file)!);
            File.WriteAllText(file, JsonSerializer.Serialize(new Saved(settings.Provider.ToString()), Json));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // The setting still shows for this session; it just won't survive a restart.
        }
    }

    private static Saved? Read(string file)
    {
        try
        {
            return File.Exists(file) ? JsonSerializer.Deserialize<Saved>(File.ReadAllText(file)) : null;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return null; // a damaged file just means the default
        }
    }
}
