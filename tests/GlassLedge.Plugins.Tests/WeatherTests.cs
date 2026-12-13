using System.IO;
using System.Text.Json;
using GlassLedge.PluginApi;
using GlassLedge.Plugins.Weather;

namespace GlassLedge.Plugins.Tests;

public sealed class WeatherTests
{
    private const string OpenMeteoJson = """
        {
          "current": { "time": "2026-12-13T13:45", "temperature_2m": 41.2, "apparent_temperature": 36.8, "relative_humidity_2m": 88,
                       "weather_code": 61, "wind_speed_10m": 9.1, "wind_direction_10m": 225, "is_day": 1 },
          "hourly": {
            "time": ["2026-12-13T12:00", "2026-12-13T13:00", "2026-12-13T14:00", "2026-12-13T15:00"],
            "temperature_2m": [40.0, 41.0, 43.0, 44.0],
            "weather_code": [61, 61, 51, 2],
            "precipitation_probability": [90, 80, 60, 20],
            "is_day": [1, 1, 1, 1]
          },
          "daily": {
            "time": ["2026-12-13", "2026-12-14"],
            "weather_code": [61, 2],
            "temperature_2m_max": [46.0, 48.0],
            "temperature_2m_min": [35.0, 33.0],
            "precipitation_probability_max": [80, 10],
            "sunrise": ["2026-12-13T07:47"],
            "sunset": ["2026-12-13T16:29"]
          }
        }
        """;

    [Fact]
    public void OpenMeteo_ReadsNowHoursAndDays()
    {
        using var json = JsonDocument.Parse(OpenMeteoJson);

        var report = OpenMeteoProvider.Parse(json.RootElement, DateTimeOffset.Now);

        Assert.Equal(41.2, report.Now.Temperature);
        Assert.Equal(WeatherCondition.Rain, report.Now.Condition);
        Assert.Equal("Light rain", report.Now.Description);
        Assert.Equal("SW", report.Now.WindDirection);
        Assert.Equal(80, report.Now.PrecipitationChance);              // the current hour's chance
        Assert.Equal(new DateTime(2026, 12, 13, 13, 0, 0), report.Hours[0].Time); // starts at this hour, not midnight
        Assert.Equal(3, report.Hours.Count);
        Assert.Equal(2, report.Days.Count);
        Assert.Equal((35.0, 46.0), (report.Days[0].Low, report.Days[0].High));
        Assert.Equal(new DateTime(2026, 12, 13, 16, 29, 0), report.Sunset);
    }

    [Fact]
    public void OpenWeatherMap_ReadsCurrentAndBuildsDaysFromThreeHourSteps()
    {
        // 1797181200 = 2026-12-13 17:00 UTC; the city is UTC-8, so 09:00 local. The forecast starts at 10:00.
        var current = """
            { "dt": 1797181200, "timezone": -28800,
              "main": { "temp": 41, "feels_like": 37, "humidity": 88 },
              "wind": { "speed": 9, "deg": 225 },
              "weather": [ { "id": 500, "description": "light rain", "icon": "10d" } ],
              "sys": { "sunrise": 1797176820, "sunset": 1797208140 } }
            """;
        var forecast = """
            { "list": [
              { "dt": 1797184800, "main": { "temp": 42, "temp_min": 40, "temp_max": 44 }, "weather": [ { "id": 500, "description": "", "icon": "10d" } ], "pop": 0.8 },
              { "dt": 1797195600, "main": { "temp": 46, "temp_min": 45, "temp_max": 47 }, "weather": [ { "id": 802, "description": "", "icon": "03d" } ], "pop": 0.2 },
              { "dt": 1797271200, "main": { "temp": 38, "temp_min": 33, "temp_max": 39 }, "weather": [ { "id": 600, "description": "", "icon": "13d" } ], "pop": 0.6 }
            ] }
            """;
        using var c = JsonDocument.Parse(current);
        using var f = JsonDocument.Parse(forecast);

        var report = OpenWeatherMapProvider.Parse(c.RootElement, f.RootElement, TemperatureUnit.Fahrenheit, DateTimeOffset.Now);

        Assert.Equal("Light rain", report.Now.Description);
        Assert.Equal(WeatherCondition.Rain, report.Now.Condition);
        Assert.Equal(new DateTime(2026, 12, 13, 10, 0, 0), report.Hours[0].Time); // local time
        Assert.Equal(new DateTime(2026, 12, 13, 16, 29, 0), report.Sunset);
        Assert.Equal(2, report.Days.Count);
        Assert.Equal((40.0, 47.0), (report.Days[0].Low, report.Days[0].High));
        Assert.Equal(80, report.Days[0].PrecipitationChance);
        Assert.Equal(WeatherCondition.Snow, report.Days[1].Condition);
    }

    [Fact]
    public void NationalWeatherService_ReadsTheHourlyForecastAndConvertsToCelsius()
    {
        var hourly = """
            { "properties": { "periods": [
              { "startTime": "2026-12-13T13:00:00-08:00", "isDaytime": true, "temperature": 41, "temperatureUnit": "F",
                "probabilityOfPrecipitation": { "value": 80 }, "relativeHumidity": { "value": 88 },
                "windSpeed": "5 to 10 mph", "windDirection": "SW", "shortForecast": "Light Rain" },
              { "startTime": "2026-12-13T14:00:00-08:00", "isDaytime": true, "temperature": 50, "temperatureUnit": "F",
                "probabilityOfPrecipitation": { "value": 20 }, "relativeHumidity": { "value": 80 },
                "windSpeed": "5 mph", "windDirection": "W", "shortForecast": "Mostly Sunny" }
            ] } }
            """;
        using var json = JsonDocument.Parse(hourly);

        var report = NwsProvider.Parse(json.RootElement, TemperatureUnit.Celsius, DateTimeOffset.Now);

        Assert.Equal(5, report.Now.Temperature, 6);                     // 41 °F
        Assert.Equal(WeatherCondition.Rain, report.Now.Condition);
        Assert.Equal(16.09, report.Now.WindSpeed!.Value, 2);             // the top of "5 to 10 mph", in km/h
        Assert.Equal(WeatherCondition.PartlyCloudy, report.Hours[1].Condition);
        Assert.Equal(10, report.Days[0].High, 6);                        // 50 °F
        Assert.Null(report.Sunset);
    }

    [Fact]
    public void NwsText_MapsToAConditionIcon()
    {
        Assert.Equal(WeatherCondition.Thunderstorm, Conditions.FromText("Thunderstorms Likely"));
        Assert.Equal(WeatherCondition.Snow, Conditions.FromText("Chance Snow Showers"));
        Assert.Equal(WeatherCondition.Fog, Conditions.FromText("Patchy Fog"));
        Assert.Equal(WeatherCondition.PartlyCloudy, Conditions.FromText("Partly Cloudy"));
        Assert.Equal(WeatherCondition.Cloudy, Conditions.FromText("Mostly Cloudy"));
        Assert.Equal(WeatherCondition.Clear, Conditions.FromText("Sunny"));
    }

    [Fact]
    public void CodesAndIcons_Map()
    {
        Assert.Equal(WeatherCondition.Thunderstorm, Conditions.FromWmo(95).Condition);
        Assert.Equal(WeatherCondition.Snow, Conditions.FromOpenWeatherMap(601));
        Assert.Equal(WeatherCondition.Overcast, Conditions.FromOpenWeatherMap(804));
        Assert.Equal("cloud-moon", Conditions.IconFor(WeatherCondition.PartlyCloudy, night: true));
        Assert.Equal("NE", Conditions.Compass(44));
        Assert.Equal("N", Conditions.Compass(355));
        foreach (var condition in Enum.GetValues<WeatherCondition>())
        {
            Assert.True(LucideIcons.All.ContainsKey(Conditions.IconFor(condition, false)));
            Assert.True(LucideIcons.All.ContainsKey(Conditions.IconFor(condition, true)));
        }
    }

    [Fact]
    public void CitySearch_ReadsMatches()
    {
        using var json = JsonDocument.Parse("""{ "results": [ { "name": "Portland", "admin1": "Oregon", "country": "United States", "latitude": 45.52, "longitude": -122.68 } ] }""");

        var place = Assert.Single(CitySearch.Parse(json.RootElement));

        Assert.Equal("Portland, Oregon, United States", place.Describe());
        Assert.Empty(CitySearch.Parse(JsonDocument.Parse("{}").RootElement));
    }

    [Fact]
    public void Settings_SurviveARestart_WithTheKeyEncrypted()
    {
        var dir = Path.Combine(Path.GetTempPath(), "weather-" + Guid.NewGuid().ToString("N"));
        try
        {
            var pane = Guid.NewGuid();
            var settings = new WeatherSettings(new WeatherLocation("Portland", "Oregon", "United States", 45.52, -122.68),
                WeatherProviderKind.OpenWeatherMap, TemperatureUnit.Celsius, "secret-key-123");
            new WeatherStore(dir).Save(pane, settings);

            Assert.Equal(settings, new WeatherStore(dir).Load(pane));
            Assert.DoesNotContain("secret-key-123", File.ReadAllText(Path.Combine(dir, $"{pane:N}.json")));
            Assert.Null(new WeatherStore(dir).Load(Guid.NewGuid()).Location);
        }
        finally
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }

    [Fact]
    public void SettingsWindow_AsksForWhatsMissing()
    {
        var place = new WeatherLocation("Portland", null, null, 45.5, -122.7);
        Assert.NotNull(WeatherSettingsWindow.Problem(WeatherSettings.Default));
        Assert.NotNull(WeatherSettingsWindow.Problem(WeatherSettings.Default with { Location = place, Provider = WeatherProviderKind.OpenWeatherMap }));
        Assert.Null(WeatherSettingsWindow.Problem(WeatherSettings.Default with { Location = place }));
    }

    [Theory]
    [InlineData(WidgetSize.Small)]
    [InlineData(WidgetSize.Medium)]
    [InlineData(WidgetSize.Large)]
    [InlineData(WidgetSize.ExtraLarge)]
    public void EverySize_BuildsFromAReport(WidgetSize size)
    {
        Sta.Run(() =>
        {
            using var json = JsonDocument.Parse(OpenMeteoJson);
            var report = OpenMeteoProvider.Parse(json.RootElement, DateTimeOffset.Now);

            var element = WeatherLayouts.Build(size, report, WeatherSettings.Default, "Portland");

            element.Measure(new System.Windows.Size(448, 420));
            Assert.True(element.DesiredSize.Width > 0);
        });
    }

    [Fact]
    public void APaneWithNoPlace_AsksForOne_AndOffersSettings()
    {
        Sta.Run(() =>
        {
            var store = new WeatherStore(Path.Combine(Path.GetTempPath(), "weather-" + Guid.NewGuid().ToString("N")));
            var view = new WeatherView(new FakeWidgetContext(), store);

            var items = view.CreateMenuItems().ToList();

            Assert.Equal(["Weather settings…", "Refresh now"], items.Select(i => (string)i.Header));
            Assert.False(items[1].IsEnabled);
            Assert.Null(view.Report);
        });
    }

    [Fact]
    public void ApplyingSettings_FetchesFromTheChosenProvider()
    {
        var fake = new FakeProvider();
        Sta.Run(() =>
        {
            var store = new WeatherStore(Path.Combine(Path.GetTempPath(), "weather-" + Guid.NewGuid().ToString("N")));
            var view = new WeatherView(new FakeWidgetContext { Size = WidgetSize.Large }, store, _ => fake);

            // The fake answers at once, so this completes without waiting on the dispatcher.
            view.ApplyAsync(WeatherSettings.Default with { Location = new WeatherLocation("Portland", null, null, 45.5, -122.7) }).GetAwaiter().GetResult();

            Assert.Same(fake.Report, view.Report);
        });
        Assert.Equal(1, fake.Calls);
    }

    private sealed class FakeProvider : IWeatherProvider
    {
        internal int Calls { get; private set; }

        internal WeatherReport Report { get; } = OpenMeteoProvider.Parse(JsonDocument.Parse(OpenMeteoJson).RootElement, DateTimeOffset.Now);

        public Task<WeatherReport> FetchAsync(WeatherLocation location, TemperatureUnit units, string apiKey, CancellationToken ct)
        {
            Calls++;
            return Task.FromResult(Report);
        }
    }
}
