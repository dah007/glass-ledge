# Google Tasks

Your Google Tasks to-do lists on the desktop: the same tasks you see beside Gmail and Google Calendar and
in the Google Tasks phone app. Add tasks, check them off, edit titles, notes and due dates, add subtasks,
switch between lists or make a new one. Each widget remembers its own list, so you can pin "Work" and
"Home" side by side.

The plugin is self-contained: everything lives in this folder, and it uses only the standard plugin API
(no changes to GlassLedge itself). It talks to Google with plain HTTPS and has no third-party dependencies.

## One-time setup: your own Google sign-in client

Google only lets an app read your tasks through an OAuth client that someone registered in Google Cloud.
GlassLedge doesn't ship one, so you make your own (free, about five minutes). That also means no one but
you and Google ever handles your sign-in.

1. Open [Google Cloud Console](https://console.cloud.google.com/) signed in with the account whose tasks
   you want, and create a project (any name, e.g. "GlassLedge").
2. **Turn on the Tasks API:** APIs & Services > Library > search **Google Tasks API** > **Enable**.
3. **Set up the consent screen:** open **Google Auth Platform** (APIs & Services > OAuth consent screen)
   and click **Get started**. Give it a name and your email.
   - **Audience: Internal** if this is a Google Workspace account. Only people in your organisation can
     use it, and Google needs no review.
   - **Audience: External** for a personal @gmail.com account. Then add yourself under **Test users**.
     While the app is in **Testing**, Google makes sign-ins expire after 7 days, so either sign in again
     weekly or click **Publish app** (you'll see an "unverified app" warning when you sign in, which is
     expected for a client only you use).
4. **Create the client:** Google Auth Platform > **Clients** > **Create client** > Application type
   **Desktop app** > **Create**, then **Download JSON**.
5. In GlassLedge: Preferences > **Allow plugins**, then right-click > **Add plugin widget** >
   **Google Tasks**. Click **Choose client file…** and pick the JSON file you downloaded.
6. Click **Sign in with Google**. Your browser opens Google's page; approve access to Google Tasks and
   come back to the desktop. Every Google Tasks widget is now signed in.

**Workspace admins:** if sign-in says the app is blocked, your admin may restrict third-party apps under
Admin console > Security > Access and data control > API controls. Internal apps (step 3) are normally
trusted; if not, the admin can mark the client id as trusted there.

## Using it

- **Add:** type in the box at the top and press Enter. New tasks go to the top of the list, as in Google's apps.
- **Check off:** click the circle. Click it again to bring a task back.
- **Edit:** click a task to open it: title, notes, due date, **Add subtask** (top-level tasks only, since
  Google Tasks has one level of subtasks), and **Delete** (press twice to confirm).
- **Lists:** click the list name to switch lists or pick **New list…** (type the name, press Enter).
- **⋯ menu:** show or hide completed tasks, open Google Tasks in the browser, sign out.
- **Refresh:** ↻, or wait. The widget re-reads its list every 3 minutes to pick up changes made elsewhere.
- **Size:** right-click > Size, as with folder widgets.

## Privacy and security

- The widget asks for one permission, `https://www.googleapis.com/auth/tasks`: your tasks, nothing else in
  your account.
- Sign-in uses Google's desktop-app flow: your browser, a loopback address (`http://127.0.0.1:<port>/`)
  that only programs on this PC can reach, and PKCE, so an intercepted code is useless.
- Your client and refresh token are saved in `%APPDATA%\GlassLedge\plugin-data\google-tasks\account.dat`,
  encrypted with Windows DPAPI for your Windows account. Per-widget choices (list, show completed) are in
  `widgets\<widget id>.json` beside it.
- **Sign out** forgets the token on this PC and asks Google to revoke it. You can also remove access at
  [myaccount.google.com/permissions](https://myaccount.google.com/permissions).
- As with every GlassLedge plugin, this is trusted code running inside the app; see
  [docs/plugins/security.md](../../docs/plugins/security.md).

## The files

| File | What it is |
| --- | --- |
| [`plugin.json`](plugin.json) | The manifest: id `google-tasks`, the entry class, and four `sizes` tiers. |
| [`GoogleTasks.csproj`](GoogleTasks.csproj) | The project, copied from `plugins/search-box`. No NuGet packages. |
| [`GoogleTasksPlugin.cs`](GoogleTasksPlugin.cs) | The entry point. Makes the one backend all widgets share. |
| [`TasksView.cs`](TasksView.cs) | The widget: setup, sign-in, task list and editor screens. |
| [`TasksStyles.cs`](TasksStyles.cs) | The controls' look, as XAML in a string, all colours from `PluginTheme`. |
| [`ITasksBackend.cs`](ITasksBackend.cs) | What the view needs from Google, as an interface the tests can fake. |
| [`GoogleTasksBackend.cs`](GoogleTasksBackend.cs) | The real backend: saved account, token refresh, sign-in, API calls. |
| [`GoogleTasksClient.cs`](GoogleTasksClient.cs) | The Tasks API v1 calls over `HttpClient`, and friendly error messages. |
| [`GoogleOAuth.cs`](GoogleOAuth.cs) | Sign-in address, code exchange, refresh and revoke. |
| [`LoopbackReceiver.cs`](LoopbackReceiver.cs) | The one-request web listener the browser returns to after sign-in. |
| [`Pkce.cs`](Pkce.cs) | PKCE verifier and challenge (RFC 7636). |
| [`ClientSecrets.cs`](ClientSecrets.cs) | Reads the client JSON file from Google Cloud Console. |
| [`PluginStorage.cs`](PluginStorage.cs) | The encrypted account file and per-widget choices. |
| [`TaskTree.cs`](TaskTree.cs), [`DueText.cs`](DueText.cs), [`Models.cs`](Models.cs) | Ordering tasks with their subtasks, "Today / Tomorrow / Overdue" text, and the records. |

## Tests

`tests/GlassLedge.Plugins.Tests/GoogleTasks/`: the API client against a fake HTTP handler (requests, paging,
401 retry, error messages), OAuth helpers (sign-in address, PKCE test vector, callback checks, token
parsing), the client-file reader, task ordering and due-date text, storage round trips, and the view
against a fake backend (screens, adding, checking off, editing, deleting, lists). No network or Google
account is needed.

```powershell
dotnet test tests/GlassLedge.Plugins.Tests
```
