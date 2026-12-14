using System.IO;
using System.Windows.Controls;
using System.Windows.Media;
using GlassLedge.Plugins.Clock;

namespace GlassLedge.Plugins.Tests;

public sealed class ClockViewTests
{
    private static readonly DateTime Afternoon = new(2026, 12, 12, 15, 30, 45);

    [Fact]
    public void Faces_PointAtTheTime()
    {
        var (seconds, minutes, hours) = FaceGeometry.Fractions(Afternoon);
        Assert.Equal(0.75, seconds, 6);
        Assert.Equal(30.75 / 60, minutes, 6);
        Assert.Equal(3.5 / 12, hours, 6);

        var (hour, minute, second) = FaceGeometry.Angles(Afternoon);
        Assert.Equal(105, hour, 6);
        Assert.Equal(184.5, minute, 6);
        Assert.Equal(270, second, 6);

        Assert.Equal(0.75, FaceGeometry.DayFraction(new DateTime(2026, 12, 12, 18, 0, 0)), 6);
        Assert.Equal(16, FillFace.LevelFor(1), 6);
        Assert.Equal(144, FillFace.LevelFor(0), 6);
    }

    [Fact]
    public void HourFormat_PicksTwelveOrTwentyFourHourTime()
    {
        var twelve = ClockSettings.Default with { Hours = HourFormat.TwelveHour };
        var twentyFour = ClockSettings.Default with { Hours = HourFormat.TwentyFourHour };

        Assert.Equal("3:30", twelve.HourMinute(Afternoon));
        Assert.NotEqual("", twelve.AmPm(Afternoon));
        Assert.Equal("15:30", twentyFour.HourMinute(Afternoon));
        Assert.Equal("", twentyFour.AmPm(Afternoon));
    }

    [Fact]
    public void TextOn_PicksWhicheverContrastsMore()
    {
        Assert.Equal(ClockColors.Night, ClockColors.TextOn(Color.FromRgb(0xFF, 0x6F, 0x5E)));
        Assert.Equal(Colors.White, ClockColors.TextOn(Color.FromRgb(0x2B, 0x30, 0x80)));
        Assert.Equal(Colors.White, ClockColors.TextOn(Color.FromArgb(0, 0, 0, 0)));
    }

    [Fact]
    public void Themes_RecogniseTheirOwnColoursOnly()
    {
        Assert.Equal(ClockTheme.Orbit3a, ClockTheme.Matching(ClockTheme.Orbit3a.Colors));
        Assert.Null(ClockTheme.Matching(ClockTheme.Orbit3a.Colors with { Accent = Colors.Lime }));
    }

    [Fact]
    public void Settings_SurviveARestart()
    {
        using var dir = new TempFolder();
        var pane = Guid.NewGuid();
        var settings = new ClockSettings(ClockFaceKind.Dial, "Tokyo office", HourFormat.TwentyFourHour, true, false,
            new ClockColors(Color.FromArgb(0x99, 1, 2, 3), Colors.Red, Colors.Lime, Colors.Blue));

        new ClockStore(dir.Path).Save(pane, settings);

        Assert.Equal(settings, new ClockStore(dir.Path).Load(pane));
        Assert.Equal(ClockSettings.Default, new ClockStore(dir.Path).Load(Guid.NewGuid()));
    }

    [Fact]
    public void AddingAClock_RecordsItsFaceImmediately()
    {
        using var dir = new TempFolder();
        var pane = Guid.NewGuid();

        var settings = new ClockStore(dir.Path).Load(pane); // a brand-new pane, never saved before

        Assert.Equal(ClockSettings.Default, settings);
        Assert.True(File.Exists(Path.Combine(dir.Path, "clock", $"{pane:N}.json")), "a new pane's face should be written, not just held in memory");
        Assert.Equal(ClockFaceKind.Digital, new ClockStore(dir.Path).Load(pane).Face); // reload reads the file, not a fresh default
    }

    [Fact]
    public void APaneMovedFromOrbitClock_KeepsItsFaceAndColours()
    {
        using var dir = new TempFolder();
        var pane = Guid.NewGuid();
        Directory.CreateDirectory(Path.Combine(dir.Path, "orbit-clock"));
        File.WriteAllText(Path.Combine(dir.Path, "orbit-clock", $"{pane:N}.json"),
            "{ \"Seconds\": \"#00FF00\", \"Minutes\": \"#0000FF\", \"Hours\": \"#0000FF\", \"Center\": \"#00FF00\" }");

        var settings = new ClockStore(dir.Path).Load(pane, "orbit-clock");

        Assert.Equal(ClockFaceKind.Orbit, settings.Face);
        Assert.True(settings.ShowSeconds);
        Assert.Equal(Color.FromRgb(0, 0, 0xFF), settings.Colors.Primary);
        Assert.Equal(Color.FromRgb(0, 0xFF, 0), settings.Colors.Accent);
        Assert.True(File.Exists(Path.Combine(dir.Path, "clock", $"{pane:N}.json"))); // now saved as the Clock's own
    }

    [Fact]
    public void APaneMovedFromDialClockWithoutSavedColours_GetsTheDialFace()
    {
        using var dir = new TempFolder();

        var settings = new ClockStore(dir.Path).Load(Guid.NewGuid(), "dial-clock");

        Assert.Equal(ClockFaceKind.Dial, settings.Face);
        Assert.True(settings.ShowSeconds);
    }

    [Fact]
    public void Display_SwitchesFaceAndShowsTheCaption()
    {
        Sta.Run(() =>
        {
            var display = new ClockDisplay();

            display.Apply(ClockSettings.Default with { Face = ClockFaceKind.Orbit, Caption = "Kitchen" }, highContrast: false);

            Assert.IsType<OrbitFace>(display.Face);
            Assert.Equal("Kitchen", display.CaptionLine.Text);
            Assert.Equal(System.Windows.Visibility.Visible, display.CaptionLine.Visibility);
        });
    }

    [Fact]
    public void Display_PutsTheDateUnderEveryFaceButDigital()
    {
        Sta.Run(() =>
        {
            var display = new ClockDisplay();

            display.Apply(ClockSettings.Default with { Face = ClockFaceKind.Dial, ShowDate = true }, highContrast: false);
            Assert.Equal(System.Windows.Visibility.Visible, display.DateLine.Visibility);

            display.Apply(ClockSettings.Default with { Face = ClockFaceKind.Digital, ShowDate = true }, highContrast: false);
            Assert.Equal(System.Windows.Visibility.Collapsed, display.DateLine.Visibility); // Digital shows its own
        });
    }

    [Fact]
    public void TimeUntilNextSecond_LandsOnTheSecondBoundary()
    {
        Assert.Equal(TimeSpan.FromMilliseconds(750), ClockView.TimeUntilNextSecond(new DateTime(2026, 1, 1, 0, 0, 0, 250)));
    }

    [Fact]
    public void TheMenu_OffersClockTypeAndClockSettings()
    {
        Sta.Run(() =>
        {
            var view = new ClockView(new FakeWidgetContext());

            var items = view.CreateMenuItems().ToList();

            Assert.Equal(2, items.Count);
            Assert.Equal("Clock type", items[0].Header);
            Assert.Equal("Clock settings…", items[1].Header);
        });
    }

    [Fact]
    public void TheClockTypeMenu_OffersEveryFaceAndChecksTheCurrentOne()
    {
        Sta.Run(() =>
        {
            var context = new FakeWidgetContext();
            var view = new ClockView(context);

            var typeMenu = view.CreateMenuItems().First();
            var faceItems = typeMenu.Items.OfType<MenuItem>().ToList();

            Assert.Equal(["Digital", "Orbit", "Dial", "Fill"], faceItems.Select(i => (string)i.Header));
            Assert.True(faceItems.Single(i => (string)i.Header == "Digital").IsChecked);
            Assert.All(faceItems.Where(i => (string)i.Header != "Digital"), i => Assert.False(i.IsChecked));
        });
    }

    [Fact]
    public void PickingAClockType_SwitchesTheFaceAndSavesIt()
    {
        Sta.Run(() =>
        {
            using var dir = new TempFolder();
            var context = new FakeWidgetContext();
            var store = new ClockStore(dir.Path);
            var view = new ClockView(context, store);

            var dialItem = view.CreateMenuItems().First().Items.OfType<MenuItem>().Single(i => (string)i.Header == "Dial");
            dialItem.RaiseEvent(new System.Windows.RoutedEventArgs(MenuItem.ClickEvent));

            Assert.Equal(ClockFaceKind.Dial, view.Settings.Face);
            Assert.IsType<DialFace>(view.Display.Face);
            Assert.Equal(ClockFaceKind.Dial, store.Load(context.WidgetId).Face);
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
    public void ThePlugin_BuildsAClockView()
    {
        Sta.Run(() => Assert.IsType<ClockView>(new ClockPlugin().CreateBody(new FakeWidgetContext())));
    }

    private sealed class TempFolder : IDisposable
    {
        public string Path { get; } = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "clock-" + Guid.NewGuid().ToString("N"));

        public void Dispose()
        {
            if (Directory.Exists(Path))
            {
                Directory.Delete(Path, recursive: true);
            }
        }
    }
}
