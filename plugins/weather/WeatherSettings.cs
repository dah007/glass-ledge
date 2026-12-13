using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace GlassLedge.Plugins.Weather;

/// <summary>What one Weather pane remembers: its place, its provider, its units, and the API key if the provider needs one.</summary>
internal sealed record WeatherSettings(WeatherLocation? Location, WeatherProviderKind Provider, TemperatureUnit Units, string ApiKey)
{
    /// <summary>No place yet, Open-Meteo, and °F in the US or °C elsewhere until the person picks.</summary>
    internal static WeatherSettings Default => new(null, WeatherProviderKind.OpenMeteo,
        System.Globalization.RegionInfo.CurrentRegion.IsMetric ? TemperatureUnit.Celsius : TemperatureUnit.Fahrenheit, "");

    internal string WindUnit => Units == TemperatureUnit.Celsius ? "km/h" : "mph";
}

/// <summary>
/// Saves each pane's settings as a small JSON file named by the pane's id, in
/// %APPDATA%\GlassLedge\plugin-data\weather (GLASSLEDGE_SETTINGS_DIR moves it for tests). An OpenWeatherMap API
/// key is encrypted for the current Windows user (DPAPI) before it's written, so it isn't sitting there in plain
/// text. A missing or unreadable file just means the defaults.
/// </summary>
internal sealed class WeatherStore(string directory)
{
    private sealed record Saved(string Provider, string Units, string? Name, string? Region, string? Country, double? Latitude, double? Longitude, string? ProtectedKey);

    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("GlassLedge.Weather.v1");
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    internal string Directory { get; } = directory;

    internal static WeatherStore ForCurrentUser()
    {
        var root = Environment.GetEnvironmentVariable("GLASSLEDGE_SETTINGS_DIR");
        if (string.IsNullOrWhiteSpace(root))
        {
            root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GlassLedge");
        }

        return new WeatherStore(Path.Combine(root, "plugin-data", "weather"));
    }

    private string FileFor(Guid paneId) => Path.Combine(Directory, $"{paneId:N}.json");

    internal WeatherSettings Load(Guid paneId)
    {
        try
        {
            var saved = JsonSerializer.Deserialize<Saved>(File.ReadAllText(FileFor(paneId)));
            if (saved is not null
                && Enum.TryParse<WeatherProviderKind>(saved.Provider, out var provider) && Enum.IsDefined(provider)
                && Enum.TryParse<TemperatureUnit>(saved.Units, out var units) && Enum.IsDefined(units))
            {
                var location = saved is { Name: { } name, Latitude: { } lat, Longitude: { } lon }
                    ? new WeatherLocation(name, saved.Region, saved.Country, lat, lon) : null;
                return new WeatherSettings(location, provider, units, Unprotect(saved.ProtectedKey));
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            // No file yet, or a damaged one: the defaults below.
        }

        return WeatherSettings.Default;
    }

    internal void Save(Guid paneId, WeatherSettings settings)
    {
        try
        {
            System.IO.Directory.CreateDirectory(Directory);
            var l = settings.Location;
            var saved = new Saved(settings.Provider.ToString(), settings.Units.ToString(), l?.Name, l?.Region, l?.Country, l?.Latitude, l?.Longitude, Protect(settings.ApiKey));
            File.WriteAllText(FileFor(paneId), JsonSerializer.Serialize(saved, Json));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException)
        {
            // The settings still apply for this session; they just won't survive a restart.
        }
    }

    private static string? Protect(string key) =>
        string.IsNullOrWhiteSpace(key) ? null : Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(key.Trim()), Entropy, DataProtectionScope.CurrentUser));

    private static string Unprotect(string? stored)
    {
        if (string.IsNullOrEmpty(stored))
        {
            return "";
        }

        try
        {
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(stored), Entropy, DataProtectionScope.CurrentUser));
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            return ""; // saved by another Windows user or damaged: ask for the key again
        }
    }
}
