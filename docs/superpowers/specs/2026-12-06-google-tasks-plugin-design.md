# Google Tasks plugin — design

## Intent

Demian asked for "a todo widget connected to a google workplace account", then for "a full feature
google tasks widget", kept "complete outside of the main project". It's a desktop widget for the
to-dos that already live in Google Tasks (beside Gmail and Calendar, and in the phone app), so they can
be seen and handled without opening a browser.

## Goals

- Show a Google Tasks list on the desktop, styled like the other plugin widgets.
- Full editing: add, check off and on, edit title, notes and due date, delete, subtasks, switch lists,
  create a list, show or hide completed tasks.
- Sign in once, stay signed in, and sign out cleanly.
- Pick up changes made elsewhere (auto refresh).

## Non-goals and anti-goals

- No changes to the core app or the plugin API (`IWidgetContext`). That was Demian's choice of option
  "Self-contained plugin" over adding per-widget storage to the API.
- No shared GlassLedge OAuth client: shipping a client id/secret would make the project the custodian of
  every user's grant, and would need Google's app verification.
- Never take the app down: every Google call is caught and turned into a status line.

## Approaches considered

1. **Self-contained plugin (chosen).** Plugin keeps its own files under
   `%APPDATA%\GlassLedge\plugin-data\google-tasks\`. Only one-line registrations outside the folder
   (solution, app ship list, tests project, plugins README table).
2. Add per-widget storage to `IWidgetContext`. Reusable by future plugins, but changes the core contract.
3. Fully separate and not shipped. Zero touches outside the folder, but no CI tests and a manual install.

Within (1): Google's .NET client libraries were rejected in favour of plain `HttpClient`. The libraries
would add several assemblies to the plugin folder, and the widget needs only six REST calls plus the
OAuth installed-app flow.

## Design

- **Sign-in:** OAuth 2.0 installed-app flow with PKCE and a loopback redirect on `127.0.0.1:<free port>`
  served by a raw `TcpListener` (no HTTP.sys URL reservation needed). The browser is opened through
  `IWidgetContext.TryOpenUri`. Scope: `https://www.googleapis.com/auth/tasks` only.
- **Client:** the person makes their own "Desktop app" OAuth client and picks its JSON file in the widget.
  The README walks through it, including the Workspace "Internal" audience and the 7-day expiry for
  External apps in Testing.
- **Storage:** the client and refresh token are kept DPAPI-encrypted (CurrentUser) in `account.dat`.
  Per-widget choices (list, show completed) go in `widgets\<WidgetId>.json`. It follows
  `GLASSLEDGE_SETTINGS_DIR` like the app does.
- **Sharing:** one backend per plugin instance, so every widget shares the sign-in, and each widget
  remembers its own list.
- **API notes:** `showHidden=true`, because tasks completed in Google's own apps come back hidden.
  "Clear completed" is left out for the same reason: cleared tasks would reappear. Reopening a task
  sends `completed: null`.
- **Sizes:** four tiers within the host's 420 px height cap.

## Left to the builder (decided in implementation)

- Delete confirms with a second press rather than a modal dialog.
- New lists are named in the add box ("New list…" menu item).
- Auto refresh runs every 3 minutes, and is skipped while typing or editing.
