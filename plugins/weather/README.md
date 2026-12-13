# Weather

The current weather and forecast for a place you pick, in the same four sizes as a folder pane. Each size
adds a layer to the one before:

| Size | What it shows |
| --- | --- |
| **Small** (170 × 170) | The place, temperature, condition icon and text, today's high and low. |
| **Medium** (364 × 170) | Adds the next five hours: time, icon and temperature. |
| **Large** (364 × 382) | Six hours, then the next four days: icon, chance of rain, and a low-to-high bar on the week's range, with a dot for now. |
| **Extra large** (448 × 420) | Adds feels-like, humidity, wind, chance of rain and the next sunrise or sunset, seven hours and five days. |

It sits in GlassLedge's glass card, so **Color…**, **Glossy** and the light, dark and High Contrast themes work
as on any pane. Icons are [Lucide](https://lucide.dev) (ISC licence, see [LICENSE-lucide.txt](LICENSE-lucide.txt)),
two-toned: coral sun, lilac moon, amber lightning, blue rain and snow; clouds in the pane's text colour.

## Using it

1. Open GlassLedge > **General** > **Allow plugins**.
2. **Add pane** > **Weather**, then right-click it > **Weather settings…**.
3. **Place**: type a city and press Enter or **Search**, then pick the right one from the list (city search is
   Open-Meteo's free geocoding, whichever provider you choose).
4. **Provider**:
   - **Open-Meteo** (the default): free, worldwide, no key.
   - **National Weather Service**: free, no key, US places only. It doesn't report sunrise, sunset or feels-like.
   - **OpenWeatherMap**: worldwide, with your own free API key (the window links to the sign-up page). Its free
     forecast comes in 3-hour steps, so the "hours" are 3 hours apart. A new key can take a couple of hours to work.
5. **Units**: °F with mph, or °C with km/h. A new pane starts on whatever your Windows region uses.

Each pane keeps its own place, provider, units and key, so you can have several cities, sizes or providers side
by side. Settings are saved in `%APPDATA%\GlassLedge\plugin-data\weather`; an OpenWeatherMap key is encrypted for
your Windows account before it's written. The pane refreshes every 15 minutes, and right-click > **Refresh now**
fetches straight away. If an update fails it keeps the last weather and says why in its tooltip.

## The files

| File | What it is |
| --- | --- |
| [`plugin.json`](plugin.json) | The manifest: id `weather`, entry assembly and class, the four `sizes`. |
| [`Weather.csproj`](Weather.csproj) | The project; ships `LICENSE-lucide.txt` beside the plugin. |
| [`WeatherPlugin.cs`](WeatherPlugin.cs) | The `IWidgetPlugin` entry point. |
| [`WeatherView.cs`](WeatherView.cs) | The pane: settings, fetching every 15 minutes, the right-click items (`IWidgetMenu`). |
| [`WeatherLayouts.cs`](WeatherLayouts.cs) | What each size shows. |
| [`WeatherModel.cs`](WeatherModel.cs) | The report, conditions, and turning each provider's codes into them. |
| [`Providers.cs`](Providers.cs) | Open-Meteo, the National Weather Service, OpenWeatherMap, and the city search. |
| [`WeatherSettings.cs`](WeatherSettings.cs) | Per-pane settings and their store (the API key DPAPI-encrypted). |
| [`WeatherSettingsWindow.cs`](WeatherSettingsWindow.cs) | The settings window. |
| [`WeatherIcon.cs`](WeatherIcon.cs), [`LucideIcons.cs`](LucideIcons.cs) | The icons: Lucide's paths, coloured per part. |
