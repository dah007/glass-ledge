<h1 align="center"><img src="media/readme-banner.png" alt="GlassLedge" width="800"></h1>

**Your favorite folders, and more, always on your desktop.** iOS-style glass widgets for Windows 11: folder
widgets, plus plugin widgets like a web **Search box** and a **Clock**, and you can write your own.

<p align="center">
  <img src="screenshots/4-windows.png" alt="GlassLedge widgets on the desktop: a collapsed purple Downloads widget, a green Projects widget of folders, a Search box plugin widget, a large Apps widget full of Windows app icons, and a pink Art widget with a +14 overflow tile layered in front of Apps" width="790">
</p>

I've always wanted a quick-access folder that's always there, in the same spot on my
desktop — so I built this small app (with the help of Claude). Each widget is a
glossy glass card showing the contents of a folder you choose as a grid of icons. Pin your
Games, your Downloads, that project folder you open twenty times a day, and glance at it
right from the desktop instead of digging through File Explorer.

Folders are just the start. **Plugins** put other things on the desktop, beginning with a web **Search box**
and a **Clock**, and anyone can write one: GlassLedge draws the widget, the plugin supplies what's inside.

## What's new in 0.9.1

- **Clock** — a second built-in plugin: the time and date, right on the desktop with no glass card
  at all. Resizable like a folder widget, 120px by default. Turn on **Preferences… > Allow plugins**,
  then **Add plugin widget > Clock**.
- **Resizable plugin widgets** — a plugin can now offer the same **Size** menu (Small / Medium /
  Large / Extra large) folder widgets already have. Clock is the first to use it.

## Earlier (0.7.0 – 0.8.0)

- **Plugins** — widgets beyond folders, starting with a **Search box**. Off by default; turn on
  **Preferences… > Allow plugins**. See [Plugins](#plugins) to write your own.
- **Layering** — right-click > **Layer** to bring a widget to the front, send it to the back, or step it one
  place forward or backward when widgets overlap.
- **Always on top** — pin a widget above every window, apps included, from the same **Layer** menu.
- **Preferences window** — start with Windows, allow plugins, and open folders in a pane right inside the
  widget instead of File Explorer.
- **Better keyboard and screen reader support** — **Go to widget** from the tray, arrow-key navigation, and
  High Contrast support.
- **A restyled installer** — the setup wizard now looks like the Preferences window.

## Features

### 🗂️ Your folders, at a glance

- **Live folder view** — every widget mirrors a real folder, with the same icons File
  Explorer shows: app icons, file-type icons, folders.
- **As many as you want** — pin any number of folders, each placed wherever you drag it.
- **Four sizes** — Small (2 × 2), Medium (4 × 2), Large (4 × 4) or Extra large (5 × 5), per widget.
- **Never truncated silently** — when a folder holds more than fits, a **+N More** tile
  opens the whole folder (in File Explorer, or in GlassLedge's pane if you've turned that on).
- **Collapsible** — fold a widget down to just its title and item count when you don't
  need the contents.
- **Browse in place** — optionally open subfolders in a pane inside the widget, with Back and Up.

### 🖥️ Part of the desktop, not in your way

- **Lives on the desktop layer** — above the wallpaper, below your app windows. Pin any widget
  **Always on top** when you want it above your apps instead.
- **You choose what's in front** — bring a widget to the front or send it to the back when widgets overlap.
- **Survives Show desktop** — widgets stay put when you press **Win+D**.
- **Out of the taskbar and Alt+Tab** — no clutter where you switch apps.
- **Matches Windows** — the glass follows your light or dark theme.

<p align="center">
  <img src="screenshots/layer-menu.png" alt="A widget's right-click menu with the Layer submenu open: Bring to front, Bring forward, Send backward, Send to back, and Always on top ticked" height="420">
</p>

### 🎨 Make each one yours

- **Rename** any widget — or clear the name to go back to the folder's.
- **Tint the glass** any color, with a full-spectrum picker, opacity slider, hex entry and
  presets.
- **Glossy glass** — a soft glare along the top, a diagonal streak and a light-to-dark edge,
  on any color. Turn it off per widget with right-click > **Glossy**.
- **An edge that matches** — the 2 px border is a shade of the widget's own color: darker on
  light glass, lighter on dark glass.
- **Always readable, on any wallpaper** — text flips between black and white to suit the color
  you pick *and* the wallpaper behind it, and pale colors over dark wallpapers (or the reverse)
  get a little more opaque so the text never sinks into the background.

<p align="center">
  <img src="screenshots/folder-right-click.png" alt="A widget's right-click menu: Refresh, Collapse, Open in File Explorer, Change folder, Rename, Color, Glossy, Size, Layer, Add widget, Add plugin widget, Remove widget, Preferences, About, Exit" height="420">
  &nbsp;&nbsp;
  <img src="screenshots/colorpicker.png" alt="Widget color dialog with a saturation/brightness square, hue and opacity sliders, a preview swatch, hex field and presets" height="420">
</p>

### ⚙️ Set it and forget it

- **Runs from the tray** — even with no widgets. Left-click the icon to hide or show
  everything at once; right-click for the full menu.
- **Remembers everything** — folder, position, size, collapsed state, name and color all
  come back on the next launch.
- **Starts with Windows** — optional, chosen during install or later in **Preferences**.
- **Never doubled up** — launching it again while it's running won't duplicate your widgets.
- **Extend it with plugins** — add widgets that aren't folders, like the built-in **Search box**
  and **Clock** (see [Plugins](#plugins)).

<p align="center">
  <img src="screenshots/trayicon.png" alt="The GlassLedge tray icon with its tooltip" height="90">
  &nbsp;&nbsp;
  <img src="screenshots/tray-menu.png" alt="Tray menu with Add widget, Close widget, Hide all, Show all, About and Exit" height="265">
  &nbsp;&nbsp;
  <img src="screenshots/preferences.png" alt="Preferences window with switches for Start with Windows, Open folders in a pane, and Allow plugins, and a warning that plugins can run code on your PC" height="265">
</p>

## Install

Download `GlassLedge-Setup-<version>.exe` (currently `GlassLedge-Setup-0.9.1.exe`) from the
[latest release](https://github.com/dah007/glass-ledge/releases/latest) and run it.

<p align="center">
  <img src="screenshots/installer-startup.png" alt="The GlassLedge installer's Startup page, with a Start with Windows option and the note: Open GlassLedge in the tray when you sign in to Windows" width="560">
</p>

- Installs GlassLedge for the current user only.
- Uses Microsoft's .NET 10 Desktop Runtime and ASP.NET Core Runtime, shared with its plugins. If either is missing,
  the installer downloads it from Microsoft, checks Microsoft signed it, and installs it; Windows asks for
  administrator permission for that step only. Already have them? Nothing is downloaded.
- Adds a Start menu shortcut and optionally starts the app when you sign in (toggle it later in **Settings > Apps > Startup**).
- Upgrading over an existing install closes the running copy first; the installer's last page offers to start it again.
- Uninstalling stops the app but keeps your settings, so reinstalling restores your widgets.

On first run you're asked to pick a folder for your first widget.

**Upgrading from Floating Window Organizer?** GlassLedge is the same app under a new name. Run the new
installer over the old one: it replaces the old version, removes the old startup entry, and your widgets are
copied over automatically on first launch (the old settings folder is left untouched).

## Using it

| Action | How |
| --- | --- |
| Move a widget | Drag anywhere on it. Its position is saved when you let go. |
| Choose which widget is on top when they overlap | Right-click a widget > **Layer** > **Bring to front**, **Bring forward**, **Send backward** or **Send to back**. Tick **Always on top** to keep a widget above every window, apps included (pinned widgets stack among themselves with the same items). Forward and backward step past the nearest widget it overlaps, so each use changes what you see; items that wouldn't change anything are greyed out. The order is remembered, and it works for plugin widgets too |
| Open a file or folder | Double-click its icon |
| See items that don't fit | Double-click the **+N** tile (opens the folder in File Explorer, or in GlassLedge's pane if **Open folders in a pane** is on) |
| Collapse to just the title row, or expand again | Double-click the title row, or right-click > **Collapse** / **Expand** |
| Re-read the folder after files change | Right-click > **Refresh** |
| Rename a widget | Right-click > **Rename**, type, press Enter (Esc cancels). Clear the name to go back to the folder's name. |
| Give a widget its own color | Right-click > **Color…**: pick a hue, shade and opacity (or type a hex value, or click a preset). **Default** returns to the Windows light/dark color. Text turns black or white automatically to stay readable against the color and your wallpaper, and the border takes a shade of the color. |
| Turn the glossy look on or off | Right-click > **Glossy** (on by default) |
| Search the web from the desktop | Turn on **Preferences… > Allow plugins**, then right-click a widget or the tray icon > **Add plugin widget** > **Search box**. Type, then press **Search** or Enter; the results open in your browser. It takes **Color…** and **Glossy** like any widget |
| See the time and date, right on the desktop | Turn on **Preferences… > Allow plugins**, then right-click a widget or the tray icon > **Add plugin widget** > **Clock**. It has no card behind it (so no **Color…** or **Glossy**), but right-click it for **Size** — the same Small/Medium/Large/Extra large choice folder widgets have; 120px by default |
| Start with Windows, open folders in a pane (double-click a folder tile; Back and Up inside the pane), allow plugins | Right-click a widget or the tray icon > **Preferences…**, then **OK** (Cancel discards) |
| See the version, or find the author's GitHub, LinkedIn and Buy Me a Coffee pages | Right-click a widget or the tray icon > **About** |
| Change folder, size (Small / Medium / Large / Extra large), add, remove, exit | Right-click the widget |

Widgets don't appear in the taskbar or Alt+Tab.

### Tray icon

The app runs in the notification area (next to the clock), even with no widgets.

| Action | How |
| --- | --- |
| Hide or show every widget | Left-click the tray icon. Hidden widgets stay hidden after a restart. |
| Add widget, Add plugin widget, Go to widget (pick one), Close widget (pick one), Hide all, Show all, Preferences, About, Exit | Right-click the tray icon |

### Keyboard and screen readers

Everything can be done without a mouse. Widgets sit on the desktop and never take focus on their own, so you move into one on purpose:

1. Press **Win+B**, arrow to the GlassLedge icon, and open its menu with the **Menu** key (or Shift+F10).
2. Choose **Go to widget** and pick one. Focus lands on its first item.

| Action | Keys |
| --- | --- |
| Move between items | Arrow keys (Tab enters and leaves the item group) |
| Open the focused item | Enter or Space |
| Open the widget's menu (Collapse, Color, Size, Remove…) | Menu key or Shift+F10 |
| Rename / Refresh | F2 / F5 |
| Give focus back to the window you came from | Esc |

In the color picker, Tab to the square or a bar and use the arrow keys (Shift or Page Up/Down for bigger steps); the hex box and presets work as usual. Screen readers announce each item by name ("Invoices, folder"), the item count, and the picker's sliders with their values. In Windows High Contrast the widgets use your system colors and drop the glass effects, and with **Transparency effects** turned off they turn solid.

## Plugins

GlassLedge can show plugin widgets: GlassLedge draws the glass, the plugin supplies what is inside. Two ship with it: the **Search box** (the worked example for writing your own) and **Clock** (the example for a widget with no glass card at all, and for one that's resizable).

<p align="center">
  <img src="screenshots/search-box.png" alt="The Search box plugin widget: a glass bar with a Search the web text box and a Search button" width="424">
  &nbsp;&nbsp;
  <img src="screenshots/clock.png" alt="The Clock plugin widget: the time and date in white text, directly on the desktop with no card behind it" width="424">
</p>

- **Use them:** Preferences > **Allow plugins** (off by default; a plugin is a program, so only add ones you trust), then **Add plugin widget**.
- **Where they live:** every plugin is in [`plugins/<plugin-name>`](plugins/README.md) in this repository, ships to `plugins\` beside the app, and your own go in `%APPDATA%\GlassLedge\plugins`.
- **Write one:** [docs/plugins/getting-started.md](docs/plugins/getting-started.md), then the [manifest](docs/plugins/manifest.md), [API](docs/plugins/api.md), [theming](docs/plugins/theming.md), [security](docs/plugins/security.md), [troubleshooting](docs/plugins/troubleshooting.md) and [architecture](docs/plugins/architecture.md) pages. Start from [`plugins/search-box`](plugins/search-box/README.md) for the usual case, or [`plugins/clock`](plugins/clock/README.md) for a widget that skips the glass card or wants the Size menu.

## Settings

Saved as JSON at `%APPDATA%\GlassLedge\settings.json`: one entry per widget
with its folder, position, size, collapsed state, custom name, color, glossy and always-on-top settings, one entry per plugin widget (plugin, position, color, glossy, always on top, and size for a plugin that offers the Size menu), the Preferences choices, the front-to-back order of the widgets, plus whether
widgets are currently hidden. Uninstalling keeps this file.

## Development Guide

[Development Guide](DEVELOPMENT_GUIDE.md)

## License

See [LICENSE](LICENSE).
