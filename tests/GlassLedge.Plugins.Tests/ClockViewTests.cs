using GlassLedge.Core.Models;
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

    [Theory]
    [InlineData(0, 0, 60)]
    [InlineData(45, 500, 14.5)]
    [InlineData(59, 500, 0.5)]
    public void TimeUntilNextMinute_IsTheGapToTheNextMinuteBoundary(int second, int millisecond, double expectedSeconds)
    {
        var now = new DateTime(2026, 1, 1, 10, 30, second, millisecond);

        var delay = ClockView.TimeUntilNextMinute(now);

        Assert.Equal(TimeSpan.FromSeconds(expectedSeconds), delay);
    }

    [Theory]
    [InlineData(WidgetSize.Small, 60, 24)]
    [InlineData(WidgetSize.Medium, 120, 48)]
    [InlineData(WidgetSize.Large, 160, 64)]
    [InlineData(WidgetSize.ExtraLarge, 200, 80)]
    public void FontSizesFor_MatchesTheSizeTier(WidgetSize size, double expectedTime, double expectedDate)
    {
        var (time, date) = ClockView.FontSizesFor(size);

        Assert.Equal(expectedTime, time);
        Assert.Equal(expectedDate, date);
    }

    [Fact]
    public void Construction_SetsFontSizesFromTheContextsCurrentSize()
    {
        Sta.Run(() =>
        {
            var context = new FakeWidgetContext { Size = WidgetSize.Large };

            var view = new ClockView(context);

            Assert.Equal(160, view.TimeText.FontSize);
            Assert.Equal(64, view.DateText.FontSize);
        });
    }

    [Fact]
    public void SizeChanged_UpdatesFontSizesLive()
    {
        Sta.Run(() =>
        {
            var context = new FakeWidgetContext { Size = WidgetSize.Medium };
            var view = new ClockView(context);

            context.Size = WidgetSize.ExtraLarge;
            context.RaiseSizeChanged();

            Assert.Equal(200, view.TimeText.FontSize);
            Assert.Equal(80, view.DateText.FontSize);
        });
    }

    [Fact]
    public void Construction_FallsBackToMediumWhenContextHasNoSize()
    {
        Sta.Run(() =>
        {
            var view = new ClockView(new FakeWidgetContext()); // Size defaults to null

            Assert.Equal(120, view.TimeText.FontSize);
            Assert.Equal(48, view.DateText.FontSize);
        });
    }

    [Fact]
    public void TwoWidgets_KeepIndependentFontSizes()
    {
        Sta.Run(() =>
        {
            var contextA = new FakeWidgetContext { Size = WidgetSize.Small };
            var contextB = new FakeWidgetContext { Size = WidgetSize.ExtraLarge };
            var a = new ClockView(contextA);
            var b = new ClockView(contextB);

            contextA.Size = WidgetSize.Large;
            contextA.RaiseSizeChanged();

            Assert.Equal(160, a.TimeText.FontSize);
            Assert.Equal(200, b.TimeText.FontSize); // unaffected by contextA's change
        });
    }
}
