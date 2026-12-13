using System.IO;
using System.Windows.Media;
using GlassLedge.Plugins.DialClock;

namespace GlassLedge.Plugins.Tests;

public sealed class DialClockViewTests
{
    [Fact]
    public void Angles_PointEachHandFromTwelveOClock()
    {
        var (hour, minute, second) = DialClockView.Angles(new DateTime(2026, 12, 12, 15, 30, 45));

        Assert.Equal(105, hour, 6);       // 3:30 sits halfway between 3 and 4
        Assert.Equal(184.5, minute, 6);   // the minute hand creeps with the seconds
        Assert.Equal(270, second, 6);     // 45 seconds is a quarter to
    }

    [Fact]
    public void Angles_AreZeroAtNoon()
    {
        Assert.Equal((0.0, 0.0, 0.0), DialClockView.Angles(new DateTime(2026, 12, 12, 12, 0, 0)));
    }

    [Fact]
    public void TimeUntilNextSecond_LandsOnTheSecondBoundary()
    {
        Assert.Equal(TimeSpan.FromMilliseconds(600), DialClockView.TimeUntilNextSecond(new DateTime(2026, 1, 1, 0, 0, 0, 400)));
    }

    [Fact]
    public void Colors_SurviveARestart()
    {
        var dir = Path.Combine(Path.GetTempPath(), "dial-clock-" + Guid.NewGuid().ToString("N"));
        try
        {
            var pane = Guid.NewGuid();
            var colors = new DialColors(Color.FromArgb(0, 0, 0, 0), Colors.Red, Colors.Lime, Colors.Blue);
            new DialColorStore(dir).Save(pane, colors);

            Assert.Equal(colors, new DialColorStore(dir).Load(pane));
            Assert.Equal(DialColors.Default, new DialColorStore(dir).Load(Guid.NewGuid()));
        }
        finally
        {
            if (Directory.Exists(dir))
            {
                Directory.Delete(dir, recursive: true);
            }
        }
    }

    [Fact]
    public void Closed_StopsTheTimer()
    {
        Sta.Run(() =>
        {
            var context = new FakeWidgetContext();
            var view = new DialClockView(context);

            context.RaiseClosed();

            Assert.False(view.Timer.IsEnabled);
        });
    }

    [Fact]
    public void TheMenu_OffersDialColors()
    {
        Sta.Run(() =>
        {
            var view = new DialClockView(new FakeWidgetContext());

            Assert.Equal("Dial colors…", Assert.Single(view.CreateMenuItems()).Header);
        });
    }

    [Fact]
    public void ThePlugin_BuildsADialClockView()
    {
        Sta.Run(() => Assert.IsType<DialClockView>(new DialClockPlugin().CreateBody(new FakeWidgetContext())));
    }
}
