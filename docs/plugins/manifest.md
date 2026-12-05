# plugin.json reference

Each plugin folder has a `plugin.json`. GlassLedge reads it **before** starting any plugin program, to list the
plugin and decide whether it can run. Comments (`//`, `/* */`) and trailing commas are allowed.

```json
{
  "id": "search-box",
  "name": "Search box",
  "version": "1.0.0",
  "description": "Type, press Search, and the web search opens in your browser.",
  "author": "dah007",
  "apiVersion": 2,
  "executable": "SearchBox.exe",
  "size": { "width": 320, "height": 40 }
}
```

| Field | Required | Rules |
| --- | --- | --- |
| `id` | yes | Lower-case letters, digits and single hyphens (`^[a-z0-9]+(-[a-z0-9]+)*$`). **Must equal the folder's name.** Unique: if two plugins share an id, the first one found is used (the app's own folder is searched first). |
| `name` | yes | Shown in the **Add plugin widget** menu and the tray's Go to / Close lists. |
| `version` | yes | The plugin's own version. Any text; semantic versions are conventional. |
| `description` | no | One line. Shown as a tooltip in the menu. |
| `author` | no | Who made it. |
| `apiVersion` | yes | `2`. A version 1 plugin (a .dll that ran inside GlassLedge) is refused with a message asking its author for an update; a higher number than this GlassLedge knows is refused with a hint to update GlassLedge. |
| `executable` | yes | The plugin's program: an `.exe` file name in the plugin's folder. No path, no `..`. The file must exist. GlassLedge starts one copy per widget. |
| `size` | no | The widget's **contents** size in device-independent pixels, `{ "width": …, "height": … }`. Width 120 to 1000, height 24 to 420. A widget with a glass card is 24 pixels bigger on each axis. Default 320 x 40. Unused if `sizes` is present. |
| `sizes` | no | Turns on the widget's right-click **Size** menu (Small/Medium/Large/Extra large, the same choice folder widgets have). An object with any of `small`, `medium`, `large` and `extraLarge`, each shaped like `size` and with the same limits. Tiers you leave out use GlassLedge's defaults (160 x 80, 320 x 160, 480 x 240, 640 x 320). At least one tier if `sizes` is present. |
| `chrome` | no | `"glass"` (default) or `"none"`. `"none"` removes the card (tint, border and gloss) outside Windows High Contrast, which always keeps the normal card. |

See the [Clock plugin](../../plugins/clock) for a `chrome: "none"` widget with a `sizes` menu.

GlassLedge checks every rule at once. A plugin that breaks any of them is skipped and doesn't appear in **Add plugin
widget**; the app doesn't show the reason yet, so use [troubleshooting.md](troubleshooting.md)'s checklist to find
it. The rules live in code at `src/GlassLedge.Core/Services/PluginManifestReader.cs`, and `PluginManifestReaderTests`
covers each one.

## Versioning the API

`apiVersion` names the plugin API the plugin was written for: `2` is the GraphQL API in
[graphql-api.md](graphql-api.md), with the plugin as its own program. The number goes up only for a breaking change.
New fields and events can arrive within version 2, so ignore event kinds and fields you don't know.

## The .NET runtime

`plugin.json` doesn't name a runtime. For a .NET plugin, GlassLedge reads the `<executable>.runtimeconfig.json` that
the build puts beside the `.exe`, and checks the runtimes it names are installed before starting the program. A
plugin built for `net10.0-windows` needs the .NET Desktop Runtime 10, which GlassLedge's installer provides. A plugin
that targets another version works too, if that runtime is installed; if not, GlassLedge names it in a notification
with a download link. A self-contained plugin, or one that isn't .NET, has no such file and is simply started.
