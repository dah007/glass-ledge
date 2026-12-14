using System.Globalization;

namespace GlassLedge.Plugins.Weather;

/// <summary>The handful of conditions the pane draws an icon for. Every provider's codes map onto these.</summary>
internal enum WeatherCondition
{
    Clear,
    PartlyCloudy,
    Cloudy,
    Overcast,
    Fog,
    Drizzle,
    Rain,
    Snow,
    Thunderstorm,
    Windy,
}

/// <summary>Where the weather comes from. Each pane picks one.</summary>
internal enum WeatherProviderKind
{
    /// <summary>open-meteo.com: free, worldwide, no key.</summary>
    OpenMeteo,

    /// <summary>weather.gov: free, no key, US locations only.</summary>
    NationalWeatherService,

    /// <summary>openweathermap.org: worldwide, needs the person's own free API key.</summary>
    OpenWeatherMap,
}

internal enum TemperatureUnit
{
    Fahrenheit,
    Celsius,
}

/// <summary>A place picked from the city search.</summary>
internal sealed record WeatherLocation(string Name, string? Region, string? Country, double Latitude, double Longitude)
{
    /// <summary>"Portland, Oregon, United States": the name with whatever region and country are known.</summary>
    internal string Describe() => string.Join(", ", new[] { Name, Region, Country }.Where(s => !string.IsNullOrWhiteSpace(s)));
}

internal sealed record CurrentWeather(
    double Temperature, double? FeelsLike, WeatherCondition Condition, string Description, bool IsNight,
    int? Humidity, double? WindSpeed, string? WindDirection, int? PrecipitationChance);

/// <summary>One hour (or one 3-hour step, for OpenWeatherMap's free forecast), in the location's own time.</summary>
internal sealed record HourForecast(DateTime Time, double Temperature, WeatherCondition Condition, bool IsNight, int? PrecipitationChance);

/// <summary>One day, in the location's own calendar.</summary>
internal sealed record DayForecast(DateTime Date, double Low, double High, WeatherCondition Condition, int? PrecipitationChance);

/// <summary>Everything the pane shows, from whichever provider. Times are the location's local times.</summary>
internal sealed record WeatherReport(
    CurrentWeather Now, IReadOnlyList<HourForecast> Hours, IReadOnlyList<DayForecast> Days,
    DateTime? Sunrise, DateTime? Sunset, DateTimeOffset FetchedAt);

/// <summary>Turning provider codes and text into <see cref="WeatherCondition"/>s, and small formatting helpers.</summary>
internal static class Conditions
{
    /// <summary>WMO weather interpretation codes, as Open-Meteo reports them.</summary>
    internal static (WeatherCondition Condition, string Description) FromWmo(int code) => code switch
    {
        0 => (WeatherCondition.Clear, "Clear"),
        1 => (WeatherCondition.Clear, "Mostly clear"),
        2 => (WeatherCondition.PartlyCloudy, "Partly cloudy"),
        3 => (WeatherCondition.Overcast, "Overcast"),
        45 or 48 => (WeatherCondition.Fog, "Fog"),
        51 or 53 or 55 => (WeatherCondition.Drizzle, "Drizzle"),
        56 or 57 => (WeatherCondition.Drizzle, "Freezing drizzle"),
        61 or 80 => (WeatherCondition.Rain, "Light rain"),
        63 or 81 => (WeatherCondition.Rain, "Rain"),
        65 or 82 => (WeatherCondition.Rain, "Heavy rain"),
        66 or 67 => (WeatherCondition.Rain, "Freezing rain"),
        71 or 85 => (WeatherCondition.Snow, "Light snow"),
        73 or 77 => (WeatherCondition.Snow, "Snow"),
        75 or 86 => (WeatherCondition.Snow, "Heavy snow"),
        95 => (WeatherCondition.Thunderstorm, "Thunderstorm"),
        96 or 99 => (WeatherCondition.Thunderstorm, "Thunderstorm, hail"),
        _ => (WeatherCondition.Cloudy, "Cloudy"),
    };

    /// <summary>OpenWeatherMap condition ids (2xx thunder, 3xx drizzle, 5xx rain, 6xx snow, 7xx haze, 80x clouds).</summary>
    internal static WeatherCondition FromOpenWeatherMap(int id) => id switch
    {
        >= 200 and < 300 => WeatherCondition.Thunderstorm,
        >= 300 and < 400 => WeatherCondition.Drizzle,
        >= 500 and < 600 => WeatherCondition.Rain,
        >= 600 and < 700 => WeatherCondition.Snow,
        771 or 781 => WeatherCondition.Windy,
        >= 700 and < 800 => WeatherCondition.Fog,
        800 => WeatherCondition.Clear,
        801 or 802 => WeatherCondition.PartlyCloudy,
        803 => WeatherCondition.Cloudy,
        _ => WeatherCondition.Overcast,
    };

    /// <summary>The National Weather Service's short forecast text ("Chance Light Rain", "Mostly Sunny").</summary>
    internal static WeatherCondition FromText(string text)
    {
        var t = text.ToLowerInvariant();
        bool Has(params string[] words) => words.Any(t.Contains);
        if (Has("thunder", "t-storm"))
        {
            return WeatherCondition.Thunderstorm;
        }

        if (Has("snow", "flurr", "sleet", "blizzard", "ice pellets", "wintry"))
        {
            return WeatherCondition.Snow;
        }

        if (Has("drizzle"))
        {
            return WeatherCondition.Drizzle;
        }

        if (Has("rain", "shower"))
        {
            return WeatherCondition.Rain;
        }

        if (Has("fog", "haze", "smoke", "mist"))
        {
            return WeatherCondition.Fog;
        }

        if (Has("partly", "mostly sunny", "mostly clear"))
        {
            return WeatherCondition.PartlyCloudy;
        }

        if (Has("mostly cloudy"))
        {
            return WeatherCondition.Cloudy;
        }

        if (Has("cloudy", "overcast"))
        {
            return WeatherCondition.Overcast;
        }

        if (Has("sunny", "clear", "fair"))
        {
            return WeatherCondition.Clear;
        }

        return Has("wind", "breezy", "blustery") ? WeatherCondition.Windy : WeatherCondition.Cloudy;
    }

    /// <summary>The Lucide icon for a condition, by day or night.</summary>
    internal static string IconFor(WeatherCondition condition, bool night) => condition switch
    {
        WeatherCondition.Clear => night ? "moon" : "sun",
        WeatherCondition.PartlyCloudy => night ? "cloud-moon" : "cloud-sun",
        WeatherCondition.Cloudy => "cloud",
        WeatherCondition.Overcast => "cloudy",
        WeatherCondition.Fog => "cloud-fog",
        WeatherCondition.Drizzle => "cloud-drizzle",
        WeatherCondition.Rain => "cloud-rain",
        WeatherCondition.Snow => "cloud-snow",
        WeatherCondition.Thunderstorm => "cloud-lightning",
        _ => "wind",
    };

    /// <summary>A wind bearing in degrees as one of 16 compass points ("SW").</summary>
    internal static string Compass(double degrees)
    {
        string[] points = ["N", "NNE", "NE", "ENE", "E", "ESE", "SE", "SSE", "S", "SSW", "SW", "WSW", "W", "WNW", "NW", "NNW"];
        var index = (int)Math.Round(((degrees % 360) + 360) % 360 / 22.5) % 16;
        return points[index];
    }

    internal static double FahrenheitToCelsius(double f) => (f - 32) * 5 / 9;

    internal static double MphToKmh(double mph) => mph * 1.609344;

    /// <summary>An hour label in the Windows time style: "2 PM" or "14:00".</summary>
    internal static string HourLabel(DateTime time)
    {
        var culture = CultureInfo.CurrentCulture;
        return culture.DateTimeFormat.ShortTimePattern.Contains('H', StringComparison.Ordinal)
            ? time.ToString("HH:00", culture)
            : time.ToString("h tt", culture);
    }

    /// <summary>A clock time in the Windows time style ("4:29 PM").</summary>
    internal static string TimeLabel(DateTime time) => time.ToString("t", CultureInfo.CurrentCulture);

    /// <summary>"Today", then short day names ("Mon").</summary>
    internal static string DayLabel(DateTime date, DateTime today) =>
        date.Date == today.Date ? "Today" : date.ToString("ddd", CultureInfo.CurrentCulture);

    internal static string Degrees(double value) => $"{Math.Round(value):0}°";
}
