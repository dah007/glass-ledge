# GlassLedge plugins

A plugin adds a new kind of widget to the desktop. Each plugin widget is a small program of its own: GlassLedge
starts it, and it talks back to GlassLedge over a local GraphQL API (plugin API version 2). GlassLedge keeps
charge of where the widget sits, its colours, its layer and its right-click menu; the plugin draws what is inside.

| If you want to… | Read |
| --- | --- |
| Use plugins, or turn them on | [Using plugins](#using-plugins) below |
| Build your first plugin (.NET) | [getting-started.md](getting-started.md) |
| Know the whole API: every query, mutation and event | [graphql-api.md](graphql-api.md), schema in [graphql-schema.graphql](graphql-schema.graphql) |
| Know the .NET SDK's types | [api.md](api.md) |
| Know every field in `plugin.json` | [manifest.md](manifest.md) |
| Match the widget's colours, light/dark and High Contrast | [theming.md](theming.md) |
| Understand the trust model and **Allow plugins** | [security.md](security.md) |
| Fix a plugin that doesn't appear or won't start | [troubleshooting.md](troubleshooting.md) |
| See how the pieces fit together | [architecture.md](architecture.md) |

The **Search box** is the worked example: [`plugins/search-box`](../../plugins/search-box/README.md). The
[Clock](../../plugins/clock/README.md) shows a widget with no glass card and a Size menu. Every plugin lives in its
own folder under [`plugins/`](../../plugins/README.md).

## Using plugins

1. Right-click a widget or the tray icon and choose **Preferences…**. Turn on **Allow plugins** and press **OK**.
   It is off by default, because a plugin is a program (see [security.md](security.md)). It takes effect straight
   away; no restart.
2. Right-click a widget or the tray icon, then **Add plugin widget** and pick one, for example **Search box**.
3. Right-click the new widget for **Color…**, **Glossy**, **Size** (when the plugin offers sizes), **Layer** (bring
   to front, send to back, always on top and so on) and **Remove widget**. These are GlassLedge's own, so they work
   the same on every plugin. A plugin can add its own items above them.

Drag a plugin widget by anything that isn't a control. Where it sits, its colour, size and glossy setting are
remembered.

The plugins that ship with GlassLedge are .NET programs and use the **.NET Desktop Runtime**, the same one
GlassLedge uses; the installer puts it on the machine if it isn't there. If a plugin needs a runtime that's missing
(for example a newer .NET), GlassLedge doesn't start it and shows a notification naming the runtime; click the
notification to download it from Microsoft.

GlassLedge looks for plugins in two places:

| Folder | For |
| --- | --- |
| `plugins\` beside `GlassLedge.exe` | Plugins that ship with the app. Built from [`./plugins`](../../plugins/README.md). |
| `%APPDATA%\GlassLedge\plugins\` | Plugins you add yourself. Create the folder if it isn't there. |

A plugin is a folder holding a `plugin.json` and the program it names in `executable`, with whatever files that
program needs. If the same id is in both places, the one beside the app wins.
