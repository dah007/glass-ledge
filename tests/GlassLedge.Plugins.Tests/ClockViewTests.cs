using GlassLedge.Plugins.Clock;

namespace GlassLedge.Plugins.Tests;

public sealed class ClockViewTests
{
    [Fact]
    public void Refresh_ShowsTheCurrentTimeAndDate()
    {
        Sta.Run(() =>
        {
            var view = new ClockView(new FakeWidgetContext());

            view.Refresh();

            Assert.Equal(DateTime.Now.ToString("t"), view.TimeText.Text);
            Assert.Equal(DateTime.Now.ToString("d"), view.DateText.Text);
        });
    }

    [Fact]
    public void Closed_StopsTheTimer()
    {
        Sta.Run(() =>
        {
            var context = new FakeWidgetContext();
            var view = new ClockView(context);

            context.RaiseClosed();

            Assert.False(view.Timer.IsEnabled);
        });
    }

    [Fact]
    public void EachWidget_HasItsOwnTimer()
    {
        Sta.Run(() =>
        {
            var contextA = new FakeWidgetContext();
            var contextB = new FakeWidgetContext();
            var a = new ClockView(contextA);
            var b = new ClockView(contextB);

            contextA.RaiseClosed();

            Assert.False(a.Timer.IsEnabled);
            Assert.True(b.Timer.IsEnabled);
        });
    }

    [Fact]
    public void ThePlugin_BuildsAClockView()
    {
        Sta.Run(() =>
        {
            var plugin = new ClockPlugin();

            var body = plugin.CreateBody(new FakeWidgetContext());

            Assert.IsType<ClockView>(body);
        });
    }
}
