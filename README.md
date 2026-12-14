<h1 align="center"><img src="media/readme-banner.png" alt="GlassLedge" width="800"></h1>

I've always wanted a quick-access folder that's always there, in the same spot on my desktop — so I built this small app (with the help of Claude). Each pane is a glossy glass card showing the contents of a folder you choose as a grid of icons. Pin your Games, your Downloads, that project folder you open twenty times a day, and glance at it
right from the desktop instead of digging through File Explorer. They are "attached" directly to the desktop. You don't have to hunt for them after you click Win+D.

Folders are just the start. **Plugins** put other things on the desktop — a web **Search box**, a **Clock**, **Weather**, and a **Fill gauge** — and anyone can write one: GlassLedge draws
the pane, the plugin supplies what's inside. There is a sample pane (search-box) for adding additional panes.

## Your favorite folders, and more, always on your desktop

Glass panes for Windows 11: folder panes, plus plugin panes — a web **Search box**, a **Clock**, **Weather**, a **Fill gauge** and more.

<p align="center">
  <img src="screenshots/4-windows.png" alt="GlassLedge panes on the desktop: a Documents pane of files and folders, a large indigo Projects pane, a collapsed Downloads pane, a Photos pane of thumbnails, a Search box plugin pane and a Clock plugin pane" width="790">
</p>

<p align="center">
  <img src="screenshots/search-box.png" alt="The Search box plugin pane: a glass bar with a Search DuckDuckGo text box and a Search button" width="424">
</p>

Clock's four faces, switched from the same **Clock type** menu:

<p align="center">
  <img src="screenshots/clock.png" alt="Clock's Digital face: the time and date as text, no card behind it" height="180">
  &nbsp;&nbsp;
  <img src="screenshots/clock-orbit.png" alt="Clock's Orbit face: the time at the centre of three rings, for the hour, minute and second" height="180">
  &nbsp;&nbsp;
  <img src="screenshots/clock-dial.png" alt="Clock's Dial face: an analog clock face with hour, minute and second hands" height="180">
  &nbsp;&nbsp;
  <img src="screenshots/clock-fill.png" alt="Clock's Fill face: a glass that fills as the day goes from midnight to midnight, with the date beneath it" height="180">
</p>

<p align="center">
  <img src="screenshots/fill-gauge.png" alt="The Fill gauge plugin pane: a glass circle showing 12% CPU use, with a thin periwinkle fill along the bottom" height="220">
  &nbsp;&nbsp;
  <img src="screenshots/weather.png" alt="The Weather plugin pane: Portland's current temperature and conditions, an hourly strip and a four-day forecast" height="220">
</p>

## What's new

- **One Clock, four faces** — Digital, Orbit, Dial and Fill, with a caption, 12/24-hour time, seconds,
  the date and your own colours, all from right-click > **Clock settings…**; **Clock type** on the same
  menu switches faces on the spot, saved as soon as you pick one. The Orbit clock and Dial clock plugins
  are now faces of Clock; their panes move over on their own.
- **Fill gauge** — a glass circle that fills with CPU or memory use, and turns coral when it's busy.
- **Weather** — current conditions and a forecast for a place you pick, from Open-Meteo, the National
  Weather Service or OpenWeatherMap, in the same four sizes as a folder pane.
- **Search box: pick your engine** — right-click > **Search with** for Google, Bing, Yahoo! or
  DuckDuckGo (the default). The hint names whichever you choose, and the pick is saved per pane.
- **Options**, not "Open GlassLedge…" — that's what the pane and tray menus call it now.

## What's new in 0.9.51

- **Clock** — a second built-in plugin: the time and date, right on the desktop with no glass card
  at all. Resizable like a folder pane, 120px by default. Turn on **Options > General > Allow plugins**,
  then **Add pane > Clock**.
- **Resizable plugin panes** — a plugin can now offer the same **Size** menu (Small / Medium /
  Large / Extra large) folder panes already have. Clock is the first to use it.

## Earlier (0.7.0 – 0.8.0)

- **Plugins** — panes beyond folders, starting with a **Search box**. Off by default; turn on
  **Options > General > Allow plugins**. See [Plugins](#plugins) to write your own.
- **Layering** — right-click > **Layer** to bring a pane to the front, send it to the back, or step it one
  place forward or backward when panes overlap.
- **Always on top** — pin a pane above every window, apps included, from the same **Layer** menu.
- **The GlassLedge window** — every pane in one list, to rename, resize, recolor or remove, plus a General page to
  start with Windows, allow plugins, and open folders in GlassLedge instead of File Explorer.
- **Better keyboard and screen reader support** — **Go to pane** from the tray, arrow-key navigation, and
  High Contrast support.
- **A restyled installer** — the setup wizard now looks like the GlassLedge window.

## Features

### 🗂️ Your folders, at a glance

- **Live folder view** — every pane mirrors a real folder, with the same icons File
  Explorer shows: app icons, file-type icons, folders.
- **As many as you want** — pin any number of folders, each placed wherever you drag it.
- **Four sizes** — Small (2 × 2), Medium (4 × 2), Large (4 × 4) or Extra large (5 × 5), per pane.
- **Never truncated silently** — when a folder holds more than fits, a **+N More** tile
  opens the whole folder (in File Explorer, or in a GlassLedge folder view if you've turned that on).
- **Collapsible** — fold a pane down to just its title and item count when you don't
  need the contents.
- **Browse in place** — optionally open subfolders in a folder view inside the pane, with Back and Up.

### 🖥️ Part of the desktop, not in your way

- **Lives on the desktop layer** — above the wallpaper, below your app windows. Pin any pane
  **Always on top** when you want it above your apps instead.
- **You choose what's in front** — bring a pane to the front or send it to the back when panes overlap.
- **Survives Show desktop** — panes stay put when you press **Win+D**.
- **Out of the taskbar and Alt+Tab** — no clutter where you switch apps.
- **Matches Windows** — the glass follows your light or dark theme.

<p align="center">
  <img src="screenshots/layer-menu.png" alt="A pane's right-click menu with the Layer submenu open: Bring to front, Bring forward, Send backward, Send to back, and Always on top" height="420">
</p>

### 🎨 Make each one yours

- **Rename** any pane — or clear the name to go back to the folder's.
- **Tint the glass** any color, with a full-spectrum picker, opacity slider, hex entry and
  presets.
- **Glossy glass** — a soft glare along the top, a diagonal streak and a light-to-dark edge,
  on any color. Turn it off per pane with right-click > **Glossy**.
- **An edge that matches** — the 2 px border is a shade of the pane's own color: darker on
  light glass, lighter on dark glass.
- **Always readable, on any wallpaper** — text flips between black and white to suit the color
  you pick *and* the wallpaper behind it, and pale colors over dark wallpapers (or the reverse)
  get a little more opaque so the text never sinks into the background.

<p align="center">  
  <img src="screenshots/colorpicker.png" alt="The Pane color dialog with a saturation/brightness square, hue and opacity sliders, a preview swatch, hex field and presets" height="420">
</p>

### ⚙️ Set it and forget it

- **Runs from the tray** — even with no panes. Left-click the icon to hide or show
  everything at once; right-click for the full menu.
- **Remembers everything** — folder, position, size, collapsed state, name and color all
  come back on the next launch.
- **Starts with Windows** — optional, chosen during install or later in **Options > General**.
- **Never doubled up** — launching it again while it's running won't duplicate your panes.
- **Extend it with plugins** — add panes that aren't folders, like the built-in **Search box**,
  **Clock**, **Weather**, and **Fill gauge** (see [Plugins](#plugins)).

<p align="center">
  <img src="screenshots/manager.png" alt="The GlassLedge window on its Panes page: a list of every pane beside the selected pane's folder, name, size, color, glossy and collapsed settings" height="265">
  <img src="screenshots/manager-general.png" alt="The GlassLedge window on its General page, with switches for Start with Windows, Open folders in GlassLedge, and Allow plugins, and a warning that plugins can run code on your PC" height="265">
</p>

## Install

Download `GlassLedge-Setup-<version>.exe` (currently `GlassLedge-Setup-0.9.5.exe`) from the
[latest release](https://github.com/dah007/glass-ledge/releases/latest) and run it.

<p align="center">
  <img src="screenshots/installer-startup.png" alt="The GlassLedge installer's Startup page, with a Start with Windows option and the note: Open GlassLedge in the tray when you sign in to Windows" width="560">
</p>

- Installs for the current user only — no admin prompt.
- Bundles the .NET runtime; nothing else to install.
- Adds a Start menu shortcut and optionally starts the app when you sign in (toggle it later in **Settings > Apps > Startup**).
- Upgrading over an existing install closes the running copy first; the installer's last page offers to start it again.
- Uninstalling stops the app but keeps your settings, so reinstalling restores your panes.

On first run you're asked to pick a folder for your first pane.

**Upgrading from Floating Window Organizer?** GlassLedge is the same app under a new name. Run the new
installer over the old one: it replaces the old version, removes the old startup entry, and your panes are
copied over automatically on first launch (the old settings folder is left untouched).

## Using it

| Action | How |
| --- | --- |
| Move a pane | Drag anywhere on it. Its position is saved when you let go. |
| Choose which pane is on top when they overlap | Right-click a pane > **Layer** > **Bring to front**, **Bring forward**, **Send backward** or **Send to back**. Tick **Always on top** to keep a pane above every window, apps included (pinned panes stack among themselves with the same items). Forward and backward step past the nearest pane it overlaps, so each use changes what you see; items that wouldn't change anything are greyed out. The order is remembered, and it works for plugin panes too |
| Open a file or folder | Double-click its icon |
| See items that don't fit | Double-click the **+N** tile (opens the folder in File Explorer, or in a GlassLedge folder view if **Open folders in GlassLedge** is on) |
| Collapse to just the title row, or expand again | Double-click the title row, or right-click > **Collapse** / **Expand** |
| Re-read the folder after files change | Right-click > **Refresh** |
| Rename a pane | Right-click > **Rename**, type, press Enter (Esc cancels). Clear the name to go back to the folder's name. |
| Give a pane its own color | Right-click > **Color…**: pick a hue, shade and opacity (or type a hex value, or click a preset). **Default** returns to the Windows light/dark color. Text turns black or white automatically to stay readable against the color and your wallpaper, and the border takes a shade of the color. |
| Turn the glossy look on or off | Right-click > **Glossy** (on by default) |
| Search the web from the desktop | Turn on **Options > General > Allow plugins**, then right-click a pane or the tray icon > **Add pane** > **Search box**. Type, then press **Search** or Enter; the results open in your browser. Right-click > **Search with** to pick Google, Bing, Yahoo! or DuckDuckGo (the default) — the hint names whichever is chosen, saved per pane. It takes **Color…** and **Glossy** like any pane |
| See the time and date, right on the desktop | Turn on **Options > General > Allow plugins**, then right-click a pane or the tray icon > **Add pane** > **Clock**. It has no card behind it (so no **Color…** or **Glossy**). Right-click it for **Clock type** (a quick switch between Digital, Orbit, Dial and Fill, saved as soon as you pick one), **Clock settings…** (face, caption, 12/24-hour, seconds, date, colours) and **Size** (Small/Medium/Large/Extra large, square; 240px by default) |
| See current weather and a forecast for a place you pick | Turn on **Options > General > Allow plugins**, then **Add pane** > **Weather**, then right-click it > **Weather settings…** to set the place, provider (Open-Meteo, National Weather Service or OpenWeatherMap) and units. Square, like Clock; Small to Extra large shows more each size up |
| Watch CPU or memory use fill a glass | Turn on **Options > General > Allow plugins**, then **Add pane** > **Fill gauge**. Right-click > **Show** for CPU or Memory, and **Fill colors…** for the liquid, its "busy" colour and the glass. Square, Small to Extra large |
| Start with Windows, open folders in GlassLedge (double-click a folder tile; Back and Up inside the folder view), allow plugins | Right-click a pane or the tray icon > **Options** > **General**. Each switch applies as soon as you flip it |
| See the version, or find the author's GitHub, LinkedIn and Buy Me a Coffee pages | Right-click a pane or the tray icon > **About** |
| Change folder, size (Small / Medium / Large / Extra large), add, remove, exit | Right-click the pane |

Panes don't appear in the taskbar or Alt+Tab.

### Tray icon

The app runs in the notification area (next to the clock), even with no panes.

| Action | How |
| --- | --- |
| Hide or show every pane | Left-click the tray icon. Hidden panes stay hidden after a restart. |
| Add pane (a folder or a plugin), Go to pane (pick one), Remove pane (pick one), Hide all panes, Show all panes, Options, About, Exit | Right-click the tray icon |

### Keyboard and screen readers

Everything can be done without a mouse. Panes sit on the desktop and never take focus on their own, so you move into one on purpose:

1. Press **Win+B**, arrow to the GlassLedge icon, and open its menu with the **Menu** key (or Shift+F10).
2. Choose **Go to pane** and pick one. Focus lands on its first item.

| Action | Keys |
| --- | --- |
| Move between items | Arrow keys (Tab enters and leaves the item group) |
| Open the focused item | Enter or Space |
| Open the pane's menu (Collapse, Color, Size, Remove…) | Menu key or Shift+F10 |
| Rename / Refresh | F2 / F5 |
| Give focus back to the window you came from | Esc |

In the color picker, Tab to the square or a bar and use the arrow keys (Shift or Page Up/Down for bigger steps); the hex box and presets work as usual. Screen readers announce each item by name ("Invoices, folder"), the item count, and the picker's sliders with their values. In Windows High Contrast the panes use your system colors and drop the glass effects, and with **Transparency effects** turned off they turn solid.

## Plugins

GlassLedge can show plugin panes: GlassLedge draws the glass, the plugin supplies what is inside. Five ship
with it:

| Plugin | What it does |
| --- | --- |
| [**Search box**](plugins/search-box/README.md) | Type, press Enter or **Search**, and it opens in your browser. Right-click > **Search with** to pick Google, Bing, Yahoo! or DuckDuckGo. The worked example for writing your own. |
| [**Clock**](plugins/clock/README.md) | Digital, Orbit, Dial or Fill, with a caption, 12/24-hour time, seconds, the date and your own colours. No glass card, and resizable — the example for both. |
| [**Weather**](plugins/weather/README.md) | Current conditions and a forecast for a place you pick, from Open-Meteo, the National Weather Service or OpenWeatherMap. |
| [**Fill gauge**](plugins/fill-gauge/README.md) | A glass circle that fills with CPU or memory use, turning coral when it's busy. |
| [**Dashboard gauge**](plugins/dash-gauge/README.md) | Two car-dashboard needle dials, CPU in the big one and memory in the small one, with a red-line from 75%. |

- **Use them:** **Options** > General > **Allow plugins** (off by default; a plugin is a program, so only add ones you trust), then **Add pane**.
- **Where they live:** every plugin is in [`plugins/<plugin-name>`](plugins/README.md) in this repository, ships to `plugins\` beside the app, and your own go in `%APPDATA%\GlassLedge\plugins`.
- **Write one:** [docs/plugins/getting-started.md](docs/plugins/getting-started.md), then the [manifest](docs/plugins/manifest.md), [API](docs/plugins/api.md), [theming](docs/plugins/theming.md), [security](docs/plugins/security.md), [troubleshooting](docs/plugins/troubleshooting.md) and [architecture](docs/plugins/architecture.md) pages. Start from [`plugins/search-box`](plugins/search-box/README.md) for the usual case, or [`plugins/clock`](plugins/clock/README.md) for a pane that skips the glass card or wants the Size menu.

## Settings

Saved as JSON at `%APPDATA%\GlassLedge\settings.json`: one entry per pane
with its folder, position, size, collapsed state, custom name, color, glossy and always-on-top settings, one entry per plugin pane (plugin, position, color, glossy, always on top, and size for a plugin that offers the Size menu), the General page choices, the front-to-back order of the panes, plus whether
panes are currently hidden. Uninstalling keeps this file.

## Development Guide

[Development Guide](DEVELOPMENT_GUIDE.md)

## License

See [LICENSE](LICENSE).
