using System.IO;
using System.Windows.Controls;
using System.Windows.Media;
using GlassLedge.Plugins.FillGauge;

namespace GlassLedge.Plugins.Tests;

public sealed class FillGaugeViewTests
{
    [Fact]
    public void Level_RunsFromTheBottomOfTheGlassToTheTop()
    {
        Assert.Equal(144, FillFace.LevelFor(0), 6);
        Assert.Equal(80, FillFace.LevelFor(0.5), 6);
        Assert.Equal(16, FillFace.LevelFor(1), 6);
        Assert.Equal(16, FillFace.LevelFor(1.7), 6); // never past full
    }

    [Theory]
    [InlineData(1000UL, 4000UL, 1250UL, 5000UL, 75.0)]  // 250 of 1000 ticks idle: 75% busy
    [InlineData(1000UL, 4000UL, 2000UL, 5000UL, 0.0)]   // all idle
    [InlineData(1000UL, 4000UL, 1000UL, 4000UL, 0.0)]   // no time passed
    public void Cpu_IsTheShareOfTimeNotIdle(ulong idle0, ulong total0, ulong idle1, ulong total1, double expected)
    {
        Assert.Equal(expected, SystemReadings.CpuBetween(idle0, total0, idle1, total1), 6);
    }

    [Fact]
    public void Memory_IsAPercentage()
    {
        var memory = SystemReadings.Memory();

        Assert.InRange(memory, 0, 100);
    }

    [Fact]
    public void Temperature_IsPlausibleOrUnavailable()
    {
        var temperature = SystemReadings.Temperature();

        Assert.True(temperature is null || temperature is >= -40 and <= 150);
    }

    [Fact]
    public void MetricAndColors_SurviveARestart()
    {
        var dir = Path.Combine(Path.GetTempPath(), "fill-gauge-" + Guid.NewGuid().ToString("N"));
        try
        {
            var pane = Guid.NewGuid();
            var colors = new FillColors(Colors.Lime, Colors.Red, Color.FromArgb(0, 0, 0, 0));
            new FillStore(dir).Save(pane, FillMetric.Memory, colors);

            Assert.Equal((FillMetric.Memory, colors), new FillStore(dir).Load(pane));
            Assert.Equal((FillMetric.Cpu, FillColors.Default), new FillStore(dir).Load(Guid.NewGuid()));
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
    public void TheMenu_OffersShowAndColors()
    {
        Sta.Run(() =>
        {
            var view = new FillGaugeView(new FakeWidgetContext());

            var items = view.CreateMenuItems().ToList();

            Assert.Equal(["Show", "Fill colors…"], items.Select(item => (string)item.Header));
            Assert.Equal(["CPU", "Memory", "Temperature"], items[0].Items.Cast<MenuItem>().Select(i => (string)i.Header));
        });
    }

    [Fact]
    public void Temperature_ShowsNaWhenUnavailable()
    {
        Sta.Run(() =>
        {
            var view = new FillGaugeView(new FakeWidgetContext());

            view.SetMetric(FillMetric.Temperature);

            if (SystemReadings.Temperature() is null)
            {
                Assert.Equal("n/a", view.Face.ValueText);
                Assert.False(view.IsHot);
            }
        });
    }

    [Fact]
    public void Closed_StopsTheTimer()
    {
        Sta.Run(() =>
        {
            var context = new FakeWidgetContext();
            var view = new FillGaugeView(context);

            context.RaiseClosed();

            Assert.False(view.Timer.IsEnabled);
        });
    }

    [Fact]
    public void ThePlugin_BuildsAFillGaugeView()
    {
        Sta.Run(() => Assert.IsType<FillGaugeView>(new FillGaugePlugin().CreateBody(new FakeWidgetContext())));
    }
}
