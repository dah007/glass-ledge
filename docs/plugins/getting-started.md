# Build your first plugin

This walks through making a .NET plugin the way the Search box was made. You need the .NET 10 SDK and a clone of the
repository. The finished example is in [`plugins/search-box`](../../plugins/search-box); keep it open beside this
page. (Writing in another language? Skip to [graphql-api.md](graphql-api.md): the plugin is any program that calls
the API.)

## 1. Copy the example

Copy `plugins/search-box` to `plugins/<your-id>`. The id is lower-case letters, digits and single hyphens
(`hello-time`, `quick-notes`). The folder name **must equal the id**.

Rename the project file (`SearchBox.csproj` to `<YourName>.csproj`) and edit it:

- `AssemblyName` and `RootNamespace` to your own names. `AssemblyName` is also the name of the `.exe`.
- In the `StageForGlassLedge` target, change the `search-box` staging folder name to your id. (Only needed if the
  plugin should ship inside the app; see step 6.)
- Keep `OutputType` `WinExe`, `UseWPF`, the `net10.0-windows` target, and the `ProjectReference` to
  `GlassLedge.PluginSdk`.

## 2. Write `plugin.json`

```json
{
  "id": "hello-time",
  "name": "Hello time",
  "version": "1.0.0",
  "description": "Shows the time.",
  "author": "you",
  "apiVersion": 2,
  "executable": "HelloTime.exe",
  "size": { "width": 200, "height": 60 }
}
```

`executable` is your built program. Every field is explained in [manifest.md](manifest.md).

## 3. Write `Main` and the contents

```csharp
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using GlassLedge.PluginSdk;

namespace HelloTime;

internal static class Program
{
    [STAThread]
    private static int Main() => PluginApp.Run(session => new HelloTimeView(session));
}

internal sealed class HelloTimeView : Grid
{
    public HelloTimeView(IWidgetSession session)
    {
        var text = new TextBlock { FontSize = 28, HorizontalAlignment = HorizontalAlignment.Center,
                                   VerticalAlignment = VerticalAlignment.Center };
        PluginTheme.Bind(text, TextBlock.ForegroundProperty, PluginTheme.Text);   // follows the widget's colours
        Children.Add(text);

        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        timer.Tick += (_, _) => text.Text = DateTime.Now.ToString("t");
        timer.Start();
        session.Closed += (_, _) => timer.Stop();
    }
}
```

`PluginApp.Run` connects to GlassLedge, opens the glass window and puts your contents in it, at the `size` from
the manifest. Return any WPF element. Colours: use the names in `PluginTheme` ([theming.md](theming.md)).

More to reach for:

- **No glass card**, just your contents on the desktop: the `chrome` field ([manifest.md](manifest.md)), as the
  [Clock plugin](../../plugins/clock) does.
- **A Size menu** (Small/Medium/Large/Extra large, as folder widgets have): the `sizes` field, plus
  `session.Size` and `session.SizeChanged`. The Clock does this too.
- **Your own right-click items**: `session.MergeMenuAsync` and `session.MenuItemClicked` ([api.md](api.md#menuiteminput)).
- **Anything else in the API** (where other widgets are, the theme as data, running GlassLedge's own menu items):
  `session.Client` ([graphql-api.md](graphql-api.md)).

## 4. Build

```powershell
dotnet build plugins/hello-time/HelloTime.csproj -c Debug
```

The output folder (`plugins/hello-time/bin/Debug/net10.0-windows/`) now holds `HelloTime.exe`, `HelloTime.dll`,
its `.runtimeconfig.json` and `.deps.json`, `GlassLedge.PluginSdk.dll` and `plugin.json`. That folder's contents are
the plugin.

Running `HelloTime.exe` by hand only shows a message: a plugin needs GlassLedge to start it.

## 5. Try it

Copy those files to `%APPDATA%\GlassLedge\plugins\hello-time\` (the folder name is the id), switch on
**Preferences > Allow plugins**, then **Add plugin widget > Hello time**. If it doesn't show up or fails to start,
see [troubleshooting.md](troubleshooting.md).

To try a change, rebuild, turn **Allow plugins** off, copy the files, and turn it on again. There's no need to exit
GlassLedge: the plugin is a separate program.

## 6. Ship it with the app (optional)

For a plugin that belongs in the repository and the installer:

1. Keep it in `plugins/<id>`, with the `StageForGlassLedge` target from the example (it copies the built files to
   `artifacts/plugins/<configuration>/<id>/`).
2. Add one line to `src/GlassLedge.App/GlassLedge.App.csproj`, beside the others:
   ```xml
   <ProjectReference Include="..\..\plugins\hello-time\HelloTime.csproj" ReferenceOutputAssembly="false" />
   ```
3. Add the project to `GlassLedge.slnx`, and tests in `tests/GlassLedge.Plugins.Tests`.

The app build then copies it to `plugins\hello-time\` beside the exe, and the installer and Store package include
it because they include the `plugins` folder. Bundled plugins are framework-dependent: they use the .NET Desktop
Runtime the installer puts on the machine, so they add only a few hundred KB each.

## 7. Test it

Your contents are a plain WPF element, so they are easy to test without GlassLedge. `tests/GlassLedge.Plugins.Tests`
has a `FakeWidgetSession` (records what the plugin asks to open, and raises `Closed`, `SizeChanged` and
`MenuItemClicked` on demand) and an `Sta` helper (WPF controls need an STA thread). See `SearchBoxViewTests` and
`ClockViewTests` for the pattern.

## Rules of thumb

- Keep building the contents quick. The widget appears when it's done.
- Catch your own errors. If the program dies, GlassLedge shows a notice; it never takes GlassLedge down, but the
  widget is gone until plugins restart.
- Don't open windows of your own, or draw a background or border on the contents. That is the glass.
- Don't move or resize the window yourself. GlassLedge decides; the SDK follows.
- Don't hard-code colours. Use `PluginTheme`, so light/dark, High Contrast and the person's colour choice all work.
- Give controls an accessible name (`AutomationProperties.SetName`) so screen readers can announce them.
