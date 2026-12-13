using System.IO;
using System.Windows.Media;
using GlassLedge.Plugins.OrbitClock;

namespace GlassLedge.Plugins.Tests;

public sealed class OrbitClockViewTests
{
    [Fact]
    public void Fractions_FillEachOrbitFromTwelveOClock()
    {
        var (seconds, minutes, hours) = OrbitClockView.Fractions(new DateTime(2026, 12, 12, 15, 30, 45));

        Assert.Equal(0.75, seconds, 6);                 // 45 of 60 seconds
        Assert.Equal(30.75 / 60, minutes, 6);           // the minute hand creeps with the seconds
        Assert.Equal(3.5 / 12, hours, 6);               // 3:30 PM on a 12-hour dial
    }

    [Fact]
    public void Fractions_AreEmptyAtTheTopOfTheDial()
    {
        Assert.Equal((0.0, 0.0, 0.0), OrbitClockView.Fractions(new DateTime(2026, 12, 12, 12, 0, 0)));
    }

    [Fact]
    public void TimeUntilNextSecond_LandsOnTheSecondBoundary()
    {
        Assert.Equal(TimeSpan.FromMilliseconds(750), OrbitClockView.TimeUntilNextSecond(new DateTime(2026, 1, 1, 0, 0, 0, 250)));
        Assert.Equal(TimeSpan.FromMilliseconds(1000), OrbitClockView.TimeUntilNextSecond(new DateTime(2026, 1, 1, 0, 0, 0, 0)));
    }

    [Fact]
    public void Refresh_ShowsTheTimeInTheCore()
    {
        Sta.Run(() =>
        {
            var view = new OrbitClockView(new FakeWidgetContext());

            view.Refresh();

            Assert.Equal(DateTime.Now.ToString("h:mm"), view.TimeText.Text);
        });
    }

    [Fact]
    public void Closed_StopsTheTimer()
    {
        Sta.Run(() =>
        {
            var context = new FakeWidgetContext();
            var view = new OrbitClockView(context);

            context.RaiseClosed();

            Assert.False(view.Timer.IsEnabled);
        });
    }

    [Fact]
    public void ThePlugin_BuildsAnOrbitClockView()
    {
        Sta.Run(() => Assert.IsType<OrbitClockView>(new OrbitClockPlugin().CreateBody(new FakeWidgetContext())));
    }

    [Fact]
    public void Colors_SurviveARestart()
    {
        var dir = Path.Combine(Path.GetTempPath(), "orbit-clock-" + Guid.NewGuid().ToString("N"));
        try
        {
            var pane = Guid.NewGuid();
            var colors = new OrbitColors(Colors.Red, Colors.Lime, Colors.Blue, Color.FromArgb(0, 0, 0, 0));
            new OrbitColorStore(dir).Save(pane, colors);

            Assert.Equal(colors, new OrbitColorStore(dir).Load(pane));
            Assert.Equal(OrbitColors.Default, new OrbitColorStore(dir).Load(Guid.NewGuid())); // a new pane starts on Orbit 3a
        }
        finally
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }

    [Theory]
    [InlineData("#FF6F5E", 0xFF, 0xFF, 0x6F, 0x5E)]
    [InlineData("80ffffff", 0x80, 0xFF, 0xFF, 0xFF)]
    public void Hex_ReadsWithAndWithoutAlpha(string text, byte a, byte r, byte g, byte b)
    {
        Assert.True(OrbitColors.TryParseHex(text, out var color));
        Assert.Equal(Color.FromArgb(a, r, g, b), color);
    }

    [Fact]
    public void CenterText_IsDarkOnLightCentersAndWhiteOtherwise()
    {
        Assert.Equal(Color.FromRgb(0x13, 0x15, 0x3D), OrbitColors.TextOn(Color.FromRgb(0xFF, 0x6F, 0x5E)));
        Assert.Equal(Colors.White, OrbitColors.TextOn(Color.FromRgb(0x13, 0x15, 0x3D)));
        Assert.Equal(Colors.White, OrbitColors.TextOn(Color.FromArgb(0, 0, 0, 0))); // see-through: text sits on the wallpaper
    }

    [Fact]
    public void TheMenu_OffersOrbitColors()
    {
        Sta.Run(() =>
        {
            var view = new OrbitClockView(new FakeWidgetContext());

            Assert.Equal("Orbit colors…", Assert.Single(view.CreateMenuItems()).Header);
        });
    }
}
