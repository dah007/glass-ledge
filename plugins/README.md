# plugins

Every GlassLedge plugin lives here, in its own folder: **`plugins/<plugin-id>/`**. The folder name is the plugin's
id, and it is the same folder that ends up (built) in `plugins\<id>\` beside the app, or in
`%APPDATA%\GlassLedge\plugins\<id>\`.

Each plugin is its own small Windows program. GlassLedge starts one copy per widget and talks to it over its GraphQL
plugin API (API version 2, [docs/plugins/graphql-api.md](../docs/plugins/graphql-api.md)).

| Plugin | What it does |
| --- | --- |
| [`search-box`](search-box/README.md) | A text box and a Search button; opens the web search in your browser. **The reference example.** |
| [`clock`](clock/README.md) | A transparent clock and date, with no glass card. |
| [`google-tasks`](google-tasks/README.md) | Your Google Tasks lists: add, edit, check off and organise tasks. Signs in with your own Google OAuth client. |

## What a plugin folder holds

```
plugins/<id>/
  <Name>.csproj     a Windows program: WinExe, net10.0-windows, UseWPF, references GlassLedge.PluginSdk
  plugin.json       the manifest (id, name, apiVersion 2, executable, size, …)
  Program.cs        Main: one line, PluginApp.Run(session => new <View>(session))
  <View>.cs         the widget's contents
  …                 the plugin's other code
  README.md         what it is, how it works, how to change it
```

## Start a new one

1. Copy [`search-box`](search-box) to `plugins/<your-id>` and rename things (the checklist is in
   [docs/plugins/getting-started.md](../docs/plugins/getting-started.md)).
2. `dotnet build plugins/<your-id>/<Name>.csproj`
3. Drop the build output in `%APPDATA%\GlassLedge\plugins\<your-id>\`, turn on **Preferences > Allow plugins**, and add
   it from **Add plugin widget**.

## Documentation

All in [docs/plugins](../docs/plugins/README.md): getting started, the GraphQL API and schema, the .NET SDK, the
`plugin.json` reference, theming, security, troubleshooting and architecture.

## Rules for plugins in this repository

- One folder per plugin, named for its id.
- Comment the code for the next reader; the Search box is the model.
- Colours only through `PluginTheme` names. No windows of its own beyond the one `PluginApp.Run` opens, and never
  move or size it directly.
- Framework-dependent, targeting the same .NET as GlassLedge, so it uses the runtime the installer provides.
- Tests go in `tests/GlassLedge.Plugins.Tests`, against `FakeWidgetSession`.
- Plugins that ship with the app are added to `src/GlassLedge.App/GlassLedge.App.csproj` (one `ProjectReference`
  line) and to `GlassLedge.slnx`.
