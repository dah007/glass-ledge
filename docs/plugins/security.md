# Security and trust

**A plugin is a program.** GlassLedge starts it as you, and it can do anything you can do: read files, use the
network, start programs. GlassLedge doesn't sandbox it.

That is why plugins are **off by default** and why the switch lives in Preferences with a warning.

## What GlassLedge does to keep you in control

- **Allow plugins is off until you turn it on.** Until then no plugin program starts and the plugin API doesn't
  listen. GlassLedge still reads each plugin's small `plugin.json` to list what's installed, but nothing in it runs.
  (After you turn plugins off again, the API keeps listening until GlassLedge exits, but every token is gone, so it
  answers nothing.)
- **Turning it off takes effect at once.** Every plugin program is told to close, and stopped if it hasn't within 2
  seconds. Saved positions, colours and sizes are kept.
- **Discovery is limited to two folders:** `plugins\` beside the app, and `%APPDATA%\GlassLedge\plugins`. Nothing is
  fetched from the internet. There is no install-from-URL.
- **The app's own plugins can't be silently replaced.** If a plugin in your own folder has the same id as one shipped
  with the app, the shipped one is used and yours is skipped.
- **A failing plugin can't take GlassLedge down.** It is a separate process. Crashes, a program that never opens its
  widget, and a missing runtime all end in a notification.

## What the plugin API allows

- It listens on `127.0.0.1` only, on a port Windows picks each time, so other computers can't reach it.
- Every request needs a widget's token: 256 random bits, made when GlassLedge starts that widget's program, passed
  only to that program, and forgotten when it stops.
- The token decides which widget is calling, and nothing in the API takes another widget's id for a change. A plugin
  can change only its own widget. It can read where other widgets are and how big they are, nothing more.
- `registerWindow` refuses a window that doesn't belong to the plugin's own process, so a plugin can't make
  GlassLedge pin some other program's window.
- Requests from web pages are refused: any request with an `Origin` header, and any whose `Host` isn't `127.0.0.1`
  or `localhost` (DNS rebinding). The in-browser GraphQL IDE is turned off.
- `openUri` opens only `http` and `https` addresses, so a well-behaved plugin has a safe way to open a link without
  starting a program.

None of this limits what the plugin program can do **outside** the API. The API's guarantees are about GlassLedge:
a plugin can't use it to tamper with other widgets.

## What you should do

- Only add plugins from sources you trust. Treat a plugin's `.exe` like any downloaded program.
- Keep **Allow plugins** off if you don't use plugins.
- Anything in `%APPDATA%\GlassLedge\plugins` is yours to review. Delete a plugin by deleting its folder.

## Microsoft Store builds

Starting programs that aren't part of the app package may not be allowed in the Store edition. Check the current
Store policy before shipping a Store build with plugins enabled; the Search box and Clock ship inside the package
itself.
