# Troubleshooting plugins

## "Add plugin widget" says "Turn on plugins in Preferences…"

**Allow plugins** is off. Preferences > Allow plugins > **OK**.

## "No plugins found", or your plugin isn't in the list

GlassLedge looked in `plugins\` beside the exe and in `%APPDATA%\GlassLedge\plugins` and didn't find your plugin as a
valid one. Check:

- The plugin is a **folder directly inside** one of those two folders (not nested another level).
- The folder holds a `plugin.json`.
- The folder's name **equals** the manifest's `id`.
- The `.exe` named by `executable` is **in that folder**. Did you build the project and copy the whole build output?
- `plugin.json` is valid ([manifest.md](manifest.md)): every required field, `"apiVersion": 2`, and sizes within the
  limits. A version 1 plugin (`"entry"` and `"entryType"` naming a .dll) no longer loads; it needs rewriting as a
  program ([getting-started.md](getting-started.md)).
- No other plugin has the same `id`. If one does, the first one found is used (the app's own folder is searched
  first).

GlassLedge skips a plugin that fails any of these checks without saying why, so go through the list above.

## Notifications when a widget starts

| Notification | Usually means |
| --- | --- |
| `…needs the .NET Desktop Runtime 10.0, which isn't installed` (or another runtime) | The plugin is a .NET program and that runtime is missing. Click the notification to download Microsoft's installer, run it, then turn **Allow plugins** off and on. |
| `…couldn't start: …` | Windows couldn't start the `.exe`: it is blocked, damaged, or not a Windows x64 program. |
| `…didn't open its widget, so it was stopped` | The program started but didn't call `registerWindow` within 20 seconds. With the SDK, this usually means an exception while building the contents; run the plugin's code under a debugger, or check it in a test with `FakeWidgetSession`. |
| `…stopped unexpectedly (exit code N)` | The program exited without being asked. `3` means it couldn't connect to GlassLedge or was refused (see standard error); anything else came from your code, most often an unhandled exception. |

## It runs, but looks wrong

- Colours don't change with **Color…**: you probably used `StaticResource` or a fixed colour. See
  [theming.md](theming.md).
- The widget jumps back after you drag it: that's GlassLedge keeping it on screen. Don't move the window yourself;
  the SDK reports drags and goes where GlassLedge says.
- The widget sits above other windows, or appears in Alt+Tab: it hasn't been registered. Check that `registerWindow`
  succeeded (the SDK does it for you).

## Running the .exe by hand does nothing useful

That's expected: it shows a message and exits with code 2. A plugin needs GlassLedge to start it, with the address and
token in its environment.

## It works on my machine but not for a friend

- Copy **everything** from the build output, not just the `.exe`: `plugin.json`, the `.dll`, `.runtimeconfig.json`,
  `.deps.json`, `GlassLedge.PluginSdk.dll` and any libraries the plugin uses.
- Your friend needs the .NET runtime your plugin targets. GlassLedge tells them which one if it is missing.

## Updating a plugin

Turn **Allow plugins** off (every plugin program exits), replace the files, and turn it on again. GlassLedge looks for
plugins each time it is turned on, so the same picks up a **new** plugin folder too. There's no need to exit
GlassLedge.
