using GlassLedge.Core.Models;
using GlassLedge.Core.Services;

namespace GlassLedge.Tests;

public sealed class RenamedPluginsTests
{
    [Fact]
    public void Apply_MovesMergedClocksToClockAndRemembersWhereTheyCameFrom()
    {
        var settings = new AppSettings();
        settings.PluginWidgets.Add(new PluginWidgetSettings { PluginId = "orbit-clock" });
        settings.PluginWidgets.Add(new PluginWidgetSettings { PluginId = "dial-clock" });
        settings.PluginWidgets.Add(new PluginWidgetSettings { PluginId = "search-box" });

        Assert.True(RenamedPlugins.Apply(settings));

        Assert.Equal(["clock", "clock", "search-box"], settings.PluginWidgets.Select(w => w.PluginId));
        Assert.Equal(["orbit-clock", "dial-clock", null], settings.PluginWidgets.Select(w => w.RenamedFrom));
    }

    [Fact]
    public void Apply_ChangesNothingWhenNoPluginWasMerged()
    {
        var settings = new AppSettings();
        settings.PluginWidgets.Add(new PluginWidgetSettings { PluginId = "clock" });

        Assert.False(RenamedPlugins.Apply(settings));
        Assert.Null(settings.PluginWidgets[0].RenamedFrom);
    }
}
