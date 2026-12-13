# Plugin install & discovery — design

## Intent

Demian's goal for the `plugin-rework` branch: a plugin should become available in GlassLedge
**while the app is running**, without a rebuild or a restart — "drop it in and it becomes
available." This doc covers how a plugin gets onto disk and gets recognized. It does not cover
how a plugin *runs* once discovered — that's the out-of-process/GraphQL plugin architecture
Demian decided on 2026-12-04/05 (separate process per widget, GlassLedge hosts a local GraphQL
API, a `GlassLedge.PluginSdk`, per-plugin token). That architecture isn't written up as a doc yet;
this one treats it as a given constraint, not something to re-derive.

## Goals

- An end user installs a plugin by picking a single `.zip` file through a file dialog; it's
  available in the **Add pane** menu immediately, no restart.
- A plugin developer can test a plugin in progress by copying a folder straight into the plugins
  directory — identical validation to the zip path, no zip, no warning — and pick it up live with
  a one-click rescan.
- Nobody installs a plugin without being told, every time, that it runs unsandboxed as part of
  GlassLedge.
- Reinstalling or updating a plugin never silently overwrites the one that was there.

## Non-goals and anti-goals

- No plugin gallery or install-from-URL — already on `architecture.md`'s "Not yet" list; unchanged.
- No code signing or signature verification of a zip's contents. Trust is the warning dialog, not
  cryptography.
- No `FileSystemWatcher` on the plugins folder. Rescans are either app-triggered (right after a
  zip install) or user-triggered (the Rescan button).
- No sandboxing of plugin code — unchanged from today; the warning dialog says so outright.
- A warning dialog so constant that people stop reading it would normally be an anti-goal, but
  Demian explicitly chose "every time, with a don't-show-again checkbox" over "once ever" — so
  that's accepted, not a risk to design around.
- A zip install that silently overwrites an existing plugin's files is a failure even if the rest
  works. A **fresh** install (no plugin with that `id` on disk yet) that requires an app restart
  before it shows up is also a failure — that's the whole point of this feature. Updating a
  plugin that's already installed is the one case allowed to restart (see "Updating an existing
  plugin" below): once a plugin's code has been loaded, nothing in the current runtime ever
  releases the file lock on it for the life of the process, so there is no way to overwrite it
  without the process exiting first.

## Constraints

- The app's own install folder (beside `GlassLedge.exe`) isn't reliably writable, especially under
  MSIX/Store packaging. Every plugin installed or dropped in by this design lands under
  `%APPDATA%\GlassLedge\plugins\<id>\` — never beside the exe. The beside-exe root stays as a
  discovery location only for plugins the app's own installer ships there (Clock, Search box);
  nothing in this doc writes to it.
- `PluginDiscovery` must never execute plugin code (`docs/plugins/security.md`). A plugin's
  manifest can't live inside its executable — it has to ship alongside it as a separate file. A
  zip is the simplest container that keeps that invariant intact.
- Manifest version strings aren't guaranteed to be semantic versions (`manifest.md`: "any text").
  Comparing old vs. new on reinstall is a display for a person to judge, not an enforced ordering.
- Installing, updating or removing a plugin never writes to anything outside that plugin's own
  folder under `%APPDATA%\GlassLedge\plugins\<id>`. There is no central registry of installed
  plugins to keep in sync — `plugin.json` is the one place a plugin's data lives, and
  `PluginDiscovery` already finds every plugin purely by scanning folders for one.
  `AppSettings.PluginWidgets` records panes someone has actually added, not which plugins exist,
  and this design never writes to it.
- Once a plugin's code has been loaded in this process, it can't be unloaded or overwritten while
  the process is still running — `PluginLoader` puts each plugin in its own `AssemblyLoadContext`
  with `isCollectible: false` (permanent for the process's life), and `PluginManager` caches the
  loaded instance until the process exits. This holds regardless of whether a pane for it is
  currently open. Updating an already-installed plugin therefore always needs the app to exit
  before its files can be replaced.

## Approaches considered

1. **Zip install (file picker) for end users, raw folder drop for developers, a manual Rescan
   button (chosen).** The install path is always app-driven, so GlassLedge always knows the exact
   moment to rescan. The developer path reuses today's discovery validation untouched. Trades
   immediacy on the dev path (a click, not automatic) for not having to build a filesystem watcher
   in this first cut.
2. **`FileSystemWatcher` over the plugins folder, for both paths.** Would make manual drops live
   with no Rescan button, and could let an end user unzip a plugin themselves instead of using a
   picker. Rejected for now: has to distinguish a finished drop from a half-copied one, has to
   cope with a `.zip` dropped directly instead of extracted, and the install-time security warning
   has nowhere to attach if the app didn't initiate the moment. Could be added later around the
   existing Rescan button rather than being required up front.
3. **Single-file package — just the executable, no zip.** Rejected: see the `PluginDiscovery`
   constraint above. The manifest has to ship as its own file, so the minimum container is already
   two files, which a zip handles most simply.

## Design

### Zip-install flow

1. **"Install plugin…" button**, manager window, in a Plugins area next to the existing "Allow
   plugins" toggle. Opens a standard file-open dialog filtered to `*.zip`.
2. **Warning, every time, before anything touches disk:** "Only install plugins from sources you
   trust — plugins run as part of GlassLedge with no sandbox," with a **"Don't show this again"**
   checkbox. Checking it flips a setting (e.g. `AppSettings.WarnBeforePluginInstall = false`) —
   reversible, surfaced back on the same Plugins area as a normal toggle, not a one-way opt-out.
3. **Extract to a temp location first**, then read `plugin.json` from the zip's root or its one
   top-level folder, through the same `PluginManifestReader` rules used today — before anything is
   copied into the real plugins folder.
4. **If `%APPDATA%\GlassLedge\plugins\<id>` already exists**, show the installed version and the
   new one (straight from each manifest, no ordering enforced) and ask only "overwrite?" —
   nothing more elaborate. Cancelling leaves the existing install untouched. This check looks only
   at `%APPDATA%\GlassLedge\plugins\<id>`; it does not also check the beside-exe built-in roster
   (Clock, Search box). A zip whose `id` happens to collide with a built-in is accepted as an
   unhandled edge case for this design — it installs as "new," then never appears in **Add pane**
   because discovery's existing first-match-wins rule keeps favoring the built-in. Not addressed
   here.
5. **Fresh install (no existing folder):** move the temp extraction straight into
   `%APPDATA%\GlassLedge\plugins\<id>` — named from the manifest's `id`, regardless of what the
   zip's internal folder was called — clean up the temp copy, and rerun discovery immediately. The
   plugin appears in **Add pane** with no restart.
6. **Overwrite confirmed (existing install):** tell the person GlassLedge needs to restart to
   apply the update, then restart it — closing the running process (which is what actually frees
   the file lock described under Constraints), replacing the files with the temp extraction, and
   relaunching. No in-place reload of an already-open pane is attempted; the restart is how the
   update takes effect, for both the plugin's files and any pane that had it open.

### Developer path

Copy a folder straight into `%APPDATA%\GlassLedge\plugins\<id>` by hand. No zip, no warning, no
overwrite confirmation — it ends up identical to a zip install's result, just arrived at directly.
It isn't picked up automatically; the developer clicks **Rescan**. This path has no app-driven
install step to attach the restart behavior to: if the developer overwrites a plugin folder whose
code is already loaded, the copy itself fails with a normal Windows file-in-use error, and they
need to close GlassLedge (or remove the pane) first. Known limitation, not addressed here.

### Rescan button

Same area of the manager window as "Install plugin…". Runs the exact discovery pass that already
runs at startup and whenever "Allow plugins" is toggled, over both roots (beside-exe for built-ins,
`%APPDATA%\GlassLedge\plugins` for everything else). No filesystem watcher.

### Manifest/discovery for apiVersion 2

Covered by the out-of-process rework, not re-derived here, but it touches this design: `entry`
will name an executable to launch instead of a DLL to load, and `entryType` presumably drops out
since there's no type to reflect into. `PluginDiscovery`'s existing checks — folder name must
equal `id`, `entry` file must exist, `apiVersion` must be supported — carry over unchanged.

## Left to the builder

- Exact wording of the warning dialog, the overwrite-confirmation dialog, and the
  restart-required notice.
- Where the temp extraction folder lives (e.g. under `%TEMP%` or a `plugins\.staging` subfolder)
  and cleanup on failure or cancel.
- Whether "Install plugin…" / "Rescan" sit on the existing General page or a new Plugins page in
  the manager window.
- Exact name/shape of the warning-suppression setting.
- Mechanism for the restart-and-apply step (e.g. a detached helper process that waits for
  GlassLedge to exit before moving the staged files into place and relaunching, vs. moving them on
  the next startup before discovery runs).
