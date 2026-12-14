using System.IO;
using System.Windows.Controls;
using GlassLedge.Plugins.DashGauge;

namespace GlassLedge.Plugins.Tests;

public sealed class DashGaugeViewTests
{
    private static string TempDir() => Path.Combine(Path.GetTempPath(), "dash-gauge-" + Guid.NewGuid().ToString("N"));

    private static void Cleanup(string dir)
    {
        if (Directory.Exists(dir))
        {
            Directory.Delete(dir, recursive: true);
        }
    }

    [Theory]
    [InlineData(0.0, -135.0)]
    [InlineData(50.0, 0.0)]
    [InlineData(100.0, 135.0)]
    [InlineData(140.0, 135.0)]   // never past the end of the scale
    [InlineData(-5.0, -135.0)]
    public void TheBigDial_Sweeps270Degrees(double percent, double angle)
    {
        Assert.Equal(angle, DashFace.Big.AngleFor(percent), 6);
    }

    [Theory]
    [InlineData(0.0, -120.0)]
    [InlineData(50.0, 0.0)]
    [InlineData(100.0, 120.0)]
    public void TheSmallDial_Sweeps240Degrees(double percent, double angle)
    {
        Assert.Equal(angle, DashFace.Small.AngleFor(percent), 6);
    }

    [Fact]
    public void Polar_ZeroDegreesIsTwelveOClock()
    {
        var (x, y) = DashFace.Polar(100, 100, 10, 0);
        Assert.Equal(100, x, 6);
        Assert.Equal(90, y, 6);

        (x, y) = DashFace.Polar(100, 100, 10, 90);
        Assert.Equal(110, x, 6);
        Assert.Equal(100, y, 6);
    }

    [Fact]
    public void TheSmallDial_OverlapsTheBigOnesEdge()
    {
        var gap = Math.Sqrt(Math.Pow(DashFace.Small.X - DashFace.Big.X, 2) + Math.Pow(DashFace.Small.Y - DashFace.Big.Y, 2));

        Assert.True(gap < DashFace.Big.Radius + DashFace.Small.Radius, "the dials should overlap");
        Assert.True(gap > DashFace.Big.Radius - DashFace.Small.Radius, "the small dial should stick out past the big one");
        Assert.True(DashFace.Small.X + DashFace.Small.Radius + 6 <= DashFace.DesignWidth);
        Assert.True(DashFace.Small.Y + DashFace.Small.Radius + 6 <= DashFace.DesignHeight);
    }

    [Fact]
    public void Settings_SurviveARestart_AndFallBackToTheDefaults()
    {
        var dir = TempDir();
        try
        {
            var pane = Guid.NewGuid();
            var settings = new DashSettings(DashMetric.Memory, DashMetric.Cpu, DashFaceStyle.Light);
            new DashStore(dir).Save(pane, settings);

            Assert.Equal(settings, new DashStore(dir).Load(pane));
            Assert.Equal(DashSettings.Default, new DashStore(dir).Load(Guid.NewGuid()));

            var damaged = Guid.NewGuid();
            File.WriteAllText(Path.Combine(dir, $"{damaged:N}.json"), "{ not json");
            Assert.Equal(DashSettings.Default, new DashStore(dir).Load(damaged));

            var unknown = Guid.NewGuid();
            File.WriteAllText(Path.Combine(dir, $"{unknown:N}.json"), """{ "Big": "Fan", "Small": "Cpu", "Face": "Chrome" }""");
            Assert.Equal(DashSettings.Default with { Small = DashMetric.Cpu }, new DashStore(dir).Load(unknown));
        }
        finally
        {
            Cleanup(dir);
        }
    }

    [Fact]
    public void ByDefault_CpuIsBigAndMemoryIsSmall()
    {
        var dir = TempDir();
        try
        {
            Sta.Run(() =>
            {
                var view = new DashGaugeView(new FakeWidgetContext(), new DashStore(dir), m => m == DashMetric.Cpu ? 37 : 68);

                Assert.Equal("37%", view.Face.BigText);
                Assert.Equal("CPU", view.Face.BigLabelText);
                Assert.Equal("68%", view.Face.SmallText);
                Assert.Equal("MEM", view.Face.SmallLabelText);
                Assert.Equal(DashFace.Big.AngleFor(37), view.Face.BigNeedleAngle, 6);
                Assert.Equal(DashFace.Small.AngleFor(68), view.Face.SmallNeedleAngle, 6);
            });
        }
        finally
        {
            Cleanup(dir);
        }
    }

    [Fact]
    public void AReadingAt75OrMore_TurnsCoral()
    {
        var dir = TempDir();
        try
        {
            Sta.Run(() =>
            {
                var view = new DashGaugeView(new FakeWidgetContext(), new DashStore(dir), m => m == DashMetric.Cpu ? 88 : 54);
                var palette = view.Face.Palette;

                Assert.Same(palette.Hot, view.Face.BigValueBrush);
                Assert.Same(palette.Main, view.Face.SmallValueBrush);
            });
        }
        finally
        {
            Cleanup(dir);
        }
    }

    [Fact]
    public void TwoDialsOnOneMetric_ShareOneReading()
    {
        var dir = TempDir();
        try
        {
            Sta.Run(() =>
            {
                var calls = 0;
                var view = new DashGaugeView(new FakeWidgetContext(), new DashStore(dir), _ => ++calls * 10);

                calls = 0;
                view.Change(view.Settings with { Small = DashMetric.Cpu });

                Assert.Equal(1, calls);
                Assert.Equal(view.Face.BigText, view.Face.SmallText);
            });
        }
        finally
        {
            Cleanup(dir);
        }
    }

    [Fact]
    public void TheMenu_OffersBothDialsAndTheFace()
    {
        var dir = TempDir();
        try
        {
            Sta.Run(() =>
            {
                var view = new DashGaugeView(new FakeWidgetContext(), new DashStore(dir), _ => 0);

                var items = view.CreateMenuItems().ToList();

                Assert.Equal(["Big dial", "Small dial", "Face"], items.Select(item => (string)item.Header));
                Assert.Equal(["CPU", "Memory"], items[0].Items.Cast<MenuItem>().Select(i => (string)i.Header));
                Assert.Equal(["Dark", "Light"], items[2].Items.Cast<MenuItem>().Select(i => (string)i.Header));
                Assert.True(items[0].Items.Cast<MenuItem>().Single(i => (string)i.Header == "CPU").IsChecked);
                Assert.True(items[1].Items.Cast<MenuItem>().Single(i => (string)i.Header == "Memory").IsChecked);
                Assert.True(items[2].Items.Cast<MenuItem>().Single(i => (string)i.Header == "Dark").IsChecked);
            });
        }
        finally
        {
            Cleanup(dir);
        }
    }

    [Fact]
    public void Changes_AreShownAndSavedForThatPane()
    {
        var dir = TempDir();
        try
        {
            Sta.Run(() =>
            {
                var context = new FakeWidgetContext();
                var view = new DashGaugeView(context, new DashStore(dir), m => m == DashMetric.Cpu ? 20 : 60);

                view.Change(new DashSettings(DashMetric.Memory, DashMetric.Cpu, DashFaceStyle.Light));

                Assert.Equal("60%", view.Face.BigText);
                Assert.Equal("MEM", view.Face.BigLabelText);
                Assert.Equal("20%", view.Face.SmallText);
                if (!System.Windows.SystemParameters.HighContrast)
                {
                    Assert.Same(DashPalette.Light, view.Face.Palette);
                }

                Assert.Equal(view.Settings, new DashStore(dir).Load(context.WidgetId));
            });
        }
        finally
        {
            Cleanup(dir);
        }
    }

    [Fact]
    public void Closed_StopsTheTimer()
    {
        var dir = TempDir();
        try
        {
            Sta.Run(() =>
            {
                var context = new FakeWidgetContext();
                var view = new DashGaugeView(context, new DashStore(dir), _ => 0);

                context.RaiseClosed();

                Assert.False(view.Timer.IsEnabled);
            });
        }
        finally
        {
            Cleanup(dir);
        }
    }

    [Fact]
    public void ThePlugin_BuildsADashGaugeView()
    {
        Sta.Run(() => Assert.IsType<DashGaugeView>(new DashGaugePlugin().CreateBody(new FakeWidgetContext())));
    }
}
