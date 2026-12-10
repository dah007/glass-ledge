using GlassLedge.Core.Models;
using GlassLedge.Core.Services;
using GlassLedge.TestSupport;

namespace GlassLedge.Tests;

public sealed class PaneCornerRadiusSettingsTests
{
    [Fact]
    public void NewAppSettings_DefaultsPaneCornerRadiusToTwentyTwo() =>
        Assert.Equal(22, new AppSettings().PaneCornerRadius);

    [Fact]
    public void PaneCornerRadius_RoundTripsThroughTheSettingsFile()
    {
        using var temp = new TempDirectory();
        var store = new JsonSettingsStore(temp.Combine("settings.json"));

        store.Save(new AppSettings { PaneCornerRadius = 7 });

        Assert.Equal(7, store.Load().PaneCornerRadius);
    }

    [Fact]
    public void PaneCornerRadius_DefaultsToTwentyTwo_WhenMissingFromAnOlderSettingsFile()
    {
        using var temp = new TempDirectory();
        var path = temp.Combine("settings.json");
        File.WriteAllText(path, "{\"SchemaVersion\":1}");
        var store = new JsonSettingsStore(path);

        Assert.Equal(22, store.Load().PaneCornerRadius);
    }
}
