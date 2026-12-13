using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Text.Json;

namespace GlassLedge.Plugins.Weather;

/// <summary>Something that can fetch a <see cref="WeatherReport"/> for a place.</summary>
internal interface IWeatherProvider
{
    Task<WeatherReport> FetchAsync(WeatherLocation location, TemperatureUnit units, string apiKey, CancellationToken ct);
}

/// <summary>A failure worth showing in the pane as it is ("Check the API key").</summary>
internal sealed class WeatherException(string message) : Exception(message);

/// <summary>The shared HTTP client and the provider for each kind.</summary>
internal static class WeatherProviders
{
    /// <summary>One client for every pane. The National Weather Service asks every caller to identify itself.</summary>
    internal static readonly HttpClient Http = CreateClient();

    internal static IWeatherProvider For(WeatherProviderKind kind) => kind switch
    {
        WeatherProviderKind.NationalWeatherService => new NwsProvider(Http),
        WeatherProviderKind.OpenWeatherMap => new OpenWeatherMapProvider(Http),
        _ => new OpenMeteoProvider(Http),
    };

    internal static string NameOf(WeatherProviderKind kind) => kind switch
    {
        WeatherProviderKind.NationalWeatherService => "National Weather Service",
        WeatherProviderKind.OpenWeatherMap => "OpenWeatherMap",
        _ => "Open-Meteo",
    };

    private static HttpClient CreateClient()
    {
        var http = new HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        http.DefaultRequestHeaders.UserAgent.ParseAdd("GlassLedge-Weather/1.0 (+https://github.com/dah007/glass-ledge)");
        return http;
    }

    internal static async Task<JsonDocument> GetJsonAsync(HttpClient http, string url, CancellationToken ct, Func<HttpStatusCode, string?>? explain = null)
    {
        using var response = await http.GetAsync(url, ct).ConfigureAwait(true);
        if (!response.IsSuccessStatusCode)
        {
            throw new WeatherException(explain?.Invoke(response.StatusCode) ?? $"The weather service answered {(int)response.StatusCode} {response.ReasonPhrase}.");
        }

        await using var stream = await response.Content.ReadAsStreamAsync(ct).ConfigureAwait(true);
        return await JsonDocument.ParseAsync(stream, cancellationToken: ct).ConfigureAwait(true);
    }

    internal static string Coordinate(double value) => value.ToString("0.####", CultureInfo.InvariantCulture);

    internal static double? NumberOrNull(this JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number ? v.GetDouble() : null;
}

/// <summary>Open-Meteo: free, worldwide, no key. https://open-meteo.com</summary>
internal sealed class OpenMeteoProvider(HttpClient http) : IWeatherProvider
{
    public async Task<WeatherReport> FetchAsync(WeatherLocation location, TemperatureUnit units, string apiKey, CancellationToken ct)
    {
        var url = "https://api.open-meteo.com/v1/forecast"
            + $"?latitude={WeatherProviders.Coordinate(location.Latitude)}&longitude={WeatherProviders.Coordinate(location.Longitude)}"
            + "&current=temperature_2m,apparent_temperature,relative_humidity_2m,weather_code,wind_speed_10m,wind_direction_10m,is_day"
            + "&hourly=temperature_2m,weather_code,precipitation_probability,is_day"
            + "&daily=weather_code,temperature_2m_max,temperature_2m_min,precipitation_probability_max,sunrise,sunset"
            + (units == TemperatureUnit.Celsius ? "&temperature_unit=celsius&wind_speed_unit=kmh" : "&temperature_unit=fahrenheit&wind_speed_unit=mph")
            + "&timezone=auto&forecast_days=6";
        using var json = await WeatherProviders.GetJsonAsync(http, url, ct).ConfigureAwait(true);
        return Parse(json.RootElement, DateTimeOffset.Now);
    }

    /// <summary>Reads Open-Meteo's answer. Its times are already the location's local times (timezone=auto).</summary>
    internal static WeatherReport Parse(JsonElement root, DateTimeOffset fetchedAt)
    {
        var current = root.GetProperty("current");
        var nowTime = DateTime.Parse(current.GetProperty("time").GetString()!, CultureInfo.InvariantCulture);
        var (condition, description) = Conditions.FromWmo(current.GetProperty("weather_code").GetInt32());

        var hourly = root.GetProperty("hourly");
        var hourTimes = hourly.GetProperty("time").EnumerateArray().Select(t => DateTime.Parse(t.GetString()!, CultureInfo.InvariantCulture)).ToList();
        var hourTemps = hourly.GetProperty("temperature_2m").EnumerateArray().ToList();
        var hourCodes = hourly.GetProperty("weather_code").EnumerateArray().ToList();
        var hourRain = hourly.GetProperty("precipitation_probability").EnumerateArray().ToList();
        var hourDay = hourly.GetProperty("is_day").EnumerateArray().ToList();
        var thisHour = new DateTime(nowTime.Year, nowTime.Month, nowTime.Day, nowTime.Hour, 0, 0);
        var hours = new List<HourForecast>();
        int? rainNow = null;
        for (var i = 0; i < hourTimes.Count && hours.Count < 12; i++)
        {
            if (hourTimes[i] < thisHour || hourTemps[i].ValueKind != JsonValueKind.Number)
            {
                continue;
            }

            int? rain = hourRain[i].ValueKind == JsonValueKind.Number ? hourRain[i].GetInt32() : null;
            rainNow ??= rain;
            hours.Add(new HourForecast(hourTimes[i], hourTemps[i].GetDouble(), Conditions.FromWmo(hourCodes[i].GetInt32()).Condition, hourDay[i].GetInt32() == 0, rain));
        }

        var daily = root.GetProperty("daily");
        var dates = daily.GetProperty("time").EnumerateArray().Select(t => DateTime.Parse(t.GetString()!, CultureInfo.InvariantCulture)).ToList();
        var highs = daily.GetProperty("temperature_2m_max").EnumerateArray().ToList();
        var lows = daily.GetProperty("temperature_2m_min").EnumerateArray().ToList();
        var codes = daily.GetProperty("weather_code").EnumerateArray().ToList();
        var rains = daily.GetProperty("precipitation_probability_max").EnumerateArray().ToList();
        var days = new List<DayForecast>();
        for (var i = 0; i < dates.Count; i++)
        {
            if (highs[i].ValueKind != JsonValueKind.Number || lows[i].ValueKind != JsonValueKind.Number)
            {
                continue;
            }

            days.Add(new DayForecast(dates[i], lows[i].GetDouble(), highs[i].GetDouble(), Conditions.FromWmo(codes[i].GetInt32()).Condition,
                rains[i].ValueKind == JsonValueKind.Number ? rains[i].GetInt32() : null));
        }

        DateTime? Day0(string name) =>
            daily.GetProperty(name).EnumerateArray().FirstOrDefault() is { ValueKind: JsonValueKind.String } v
                ? DateTime.Parse(v.GetString()!, CultureInfo.InvariantCulture) : null;

        var now = new CurrentWeather(
            current.GetProperty("temperature_2m").GetDouble(), current.NumberOrNull("apparent_temperature"), condition, description,
            current.GetProperty("is_day").GetInt32() == 0, (int?)current.NumberOrNull("relative_humidity_2m"),
            current.NumberOrNull("wind_speed_10m"),
            current.NumberOrNull("wind_direction_10m") is { } bearing ? Conditions.Compass(bearing) : null, rainNow);
        return new WeatherReport(now, hours, days, Day0("sunrise"), Day0("sunset"), fetchedAt);
    }
}

/// <summary>
/// The US National Weather Service: free, no key, US locations only. https://www.weather.gov/documentation/services-web-api
/// Two calls: /points finds the forecast grid for the place, then its hourly forecast. Days are built from the
/// hourly forecast (about a week of it); the condition for a day is the one around midday.
/// </summary>
internal sealed class NwsProvider(HttpClient http) : IWeatherProvider
{
    public async Task<WeatherReport> FetchAsync(WeatherLocation location, TemperatureUnit units, string apiKey, CancellationToken ct)
    {
        var pointUrl = $"https://api.weather.gov/points/{WeatherProviders.Coordinate(location.Latitude)},{WeatherProviders.Coordinate(location.Longitude)}";
        using var point = await WeatherProviders.GetJsonAsync(http, pointUrl, ct,
            status => status == HttpStatusCode.NotFound ? "The National Weather Service only covers the US. Pick another provider." : null).ConfigureAwait(true);
        var hourlyUrl = point.RootElement.GetProperty("properties").GetProperty("forecastHourly").GetString()
            ?? throw new WeatherException("The National Weather Service has no forecast for this place.");
        using var hourly = await WeatherProviders.GetJsonAsync(http, hourlyUrl, ct).ConfigureAwait(true);
        return Parse(hourly.RootElement, units, DateTimeOffset.Now);
    }

    /// <summary>Reads the hourly forecast. Temperatures come in °F and wind as "9 mph"; both are converted for Celsius.</summary>
    internal static WeatherReport Parse(JsonElement root, TemperatureUnit units, DateTimeOffset fetchedAt)
    {
        double Temp(JsonElement p)
        {
            var t = p.GetProperty("temperature").GetDouble();
            var inF = p.TryGetProperty("temperatureUnit", out var u) && u.GetString() == "F";
            return units == TemperatureUnit.Celsius && inF ? Conditions.FahrenheitToCelsius(t) : t;
        }

        static int? Value(JsonElement p, string name) =>
            p.TryGetProperty(name, out var o) && o.ValueKind == JsonValueKind.Object && o.TryGetProperty("value", out var v) && v.ValueKind == JsonValueKind.Number
                ? (int)Math.Round(v.GetDouble()) : null;

        var periods = root.GetProperty("properties").GetProperty("periods").EnumerateArray().ToList();
        if (periods.Count == 0)
        {
            throw new WeatherException("The National Weather Service sent an empty forecast.");
        }

        var hours = periods.Take(12).Select(p => new HourForecast(
            DateTimeOffset.Parse(p.GetProperty("startTime").GetString()!, CultureInfo.InvariantCulture).DateTime,
            Temp(p), Conditions.FromText(p.GetProperty("shortForecast").GetString() ?? ""), !p.GetProperty("isDaytime").GetBoolean(),
            Value(p, "probabilityOfPrecipitation"))).ToList();

        var days = periods
            .GroupBy(p => DateTimeOffset.Parse(p.GetProperty("startTime").GetString()!, CultureInfo.InvariantCulture).DateTime.Date)
            .Take(6)
            .Select(g =>
            {
                var midday = g.OrderBy(p => Math.Abs(DateTimeOffset.Parse(p.GetProperty("startTime").GetString()!, CultureInfo.InvariantCulture).Hour - 13)).First();
                return new DayForecast(g.Key, g.Min(Temp), g.Max(Temp), Conditions.FromText(midday.GetProperty("shortForecast").GetString() ?? ""),
                    g.Select(p => Value(p, "probabilityOfPrecipitation")).Max());
            }).ToList();

        var first = periods[0];
        var text = first.GetProperty("shortForecast").GetString() ?? "";
        double? wind = null;
        if (first.TryGetProperty("windSpeed", out var w) && w.GetString() is { } windText)
        {
            // "9 mph" or "5 to 10 mph": take the last number.
            var numbers = windText.Split(' ').Select(s => double.TryParse(s, NumberStyles.Float, CultureInfo.InvariantCulture, out var n) ? n : (double?)null).Where(n => n is not null).ToList();
            if (numbers.Count > 0)
            {
                wind = units == TemperatureUnit.Celsius ? Conditions.MphToKmh(numbers[^1]!.Value) : numbers[^1];
            }
        }

        var now = new CurrentWeather(Temp(first), null, Conditions.FromText(text), text, !first.GetProperty("isDaytime").GetBoolean(),
            Value(first, "relativeHumidity"), wind, first.TryGetProperty("windDirection", out var d) ? d.GetString() : null, Value(first, "probabilityOfPrecipitation"));
        return new WeatherReport(now, hours, days, null, null, fetchedAt);
    }
}

/// <summary>
/// OpenWeatherMap's free API (current weather plus the 5-day / 3-hour forecast), with the person's own key.
/// https://openweathermap.org/api. Its "hours" are 3-hour steps; days are built from them.
/// </summary>
internal sealed class OpenWeatherMapProvider(HttpClient http) : IWeatherProvider
{
    public async Task<WeatherReport> FetchAsync(WeatherLocation location, TemperatureUnit units, string apiKey, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(apiKey))
        {
            throw new WeatherException("OpenWeatherMap needs your API key. Add it in Weather settings.");
        }

        var query = $"?lat={WeatherProviders.Coordinate(location.Latitude)}&lon={WeatherProviders.Coordinate(location.Longitude)}"
            + $"&units={(units == TemperatureUnit.Celsius ? "metric" : "imperial")}&appid={Uri.EscapeDataString(apiKey.Trim())}";
        static string? Explain(HttpStatusCode status) => status == HttpStatusCode.Unauthorized
            ? "OpenWeatherMap didn't accept the API key. New keys can take a couple of hours to start working." : null;
        using var current = await WeatherProviders.GetJsonAsync(http, "https://api.openweathermap.org/data/2.5/weather" + query, ct, Explain).ConfigureAwait(true);
        using var forecast = await WeatherProviders.GetJsonAsync(http, "https://api.openweathermap.org/data/2.5/forecast" + query, ct, Explain).ConfigureAwait(true);
        return Parse(current.RootElement, forecast.RootElement, units, DateTimeOffset.Now);
    }

    /// <summary>Reads both answers. Times are Unix seconds; the city's UTC offset turns them into its local time.</summary>
    internal static WeatherReport Parse(JsonElement current, JsonElement forecast, TemperatureUnit units, DateTimeOffset fetchedAt)
    {
        var offset = TimeSpan.FromSeconds(current.GetProperty("timezone").GetInt32());
        DateTime Local(long unix) => DateTimeOffset.FromUnixTimeSeconds(unix).ToOffset(offset).DateTime;
        static (WeatherCondition, string, bool) Sky(JsonElement e)
        {
            var w = e.GetProperty("weather")[0];
            var description = w.GetProperty("description").GetString() ?? "";
            var night = w.TryGetProperty("icon", out var icon) && icon.GetString()?.EndsWith('n') == true;
            return (Conditions.FromOpenWeatherMap(w.GetProperty("id").GetInt32()), description.Length > 0 ? char.ToUpperInvariant(description[0]) + description[1..] : description, night);
        }

        var steps = forecast.GetProperty("list").EnumerateArray().Select(e =>
        {
            var (condition, _, night) = Sky(e);
            int? rain = e.TryGetProperty("pop", out var pop) ? (int)Math.Round(pop.GetDouble() * 100) : null;
            var main = e.GetProperty("main");
            return (Time: Local(e.GetProperty("dt").GetInt64()), Temp: main.GetProperty("temp").GetDouble(),
                Low: main.GetProperty("temp_min").GetDouble(), High: main.GetProperty("temp_max").GetDouble(), Condition: condition, Night: night, Rain: rain);
        }).ToList();

        var main = current.GetProperty("main");
        var (nowCondition, nowText, nowNight) = Sky(current);
        var nowTemp = main.GetProperty("temp").GetDouble();
        var hours = steps.Take(12).Select(s => new HourForecast(s.Time, s.Temp, s.Condition, s.Night, s.Rain)).ToList();
        var today = Local(current.GetProperty("dt").GetInt64()).Date;
        var days = steps.GroupBy(s => s.Time.Date).Take(6).Select(g =>
        {
            var midday = g.OrderBy(s => Math.Abs(s.Time.Hour - 13)).First();
            var low = g.Min(s => s.Low);
            var high = g.Max(s => s.High);
            if (g.Key == today)
            {
                (low, high) = (Math.Min(low, nowTemp), Math.Max(high, nowTemp));
            }

            return new DayForecast(g.Key, low, high, midday.Condition, g.Max(s => s.Rain));
        }).ToList();

        double? wind = null;
        string? direction = null;
        if (current.TryGetProperty("wind", out var w))
        {
            wind = w.NumberOrNull("speed") is { } speed ? (units == TemperatureUnit.Celsius ? speed * 3.6 : speed) : null; // metric is m/s
            direction = w.NumberOrNull("deg") is { } deg ? Conditions.Compass(deg) : null;
        }

        var sys = current.GetProperty("sys");
        var now = new CurrentWeather(nowTemp, main.NumberOrNull("feels_like"), nowCondition, nowText, nowNight,
            (int?)main.NumberOrNull("humidity"), wind, direction, steps.FirstOrDefault().Rain);
        return new WeatherReport(now, hours, days, Local(sys.GetProperty("sunrise").GetInt64()), Local(sys.GetProperty("sunset").GetInt64()), fetchedAt);
    }
}

/// <summary>City search through Open-Meteo's free geocoding (no key), whichever provider the pane uses.</summary>
internal static class CitySearch
{
    internal static async Task<IReadOnlyList<WeatherLocation>> FindAsync(string name, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(name))
        {
            return [];
        }

        var language = CultureInfo.CurrentUICulture.TwoLetterISOLanguageName;
        var url = $"https://geocoding-api.open-meteo.com/v1/search?name={Uri.EscapeDataString(name.Trim())}&count=8&language={language}&format=json";
        using var json = await WeatherProviders.GetJsonAsync(WeatherProviders.Http, url, ct).ConfigureAwait(true);
        return Parse(json.RootElement);
    }

    internal static IReadOnlyList<WeatherLocation> Parse(JsonElement root) =>
        root.TryGetProperty("results", out var results)
            ? results.EnumerateArray().Select(r => new WeatherLocation(
                r.GetProperty("name").GetString() ?? "",
                r.TryGetProperty("admin1", out var a) ? a.GetString() : null,
                r.TryGetProperty("country", out var c) ? c.GetString() : null,
                r.GetProperty("latitude").GetDouble(), r.GetProperty("longitude").GetDouble())).ToList()
            : [];
}
