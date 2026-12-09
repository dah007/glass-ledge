using GlassLedge.Core.Models;
using GlassLedge.Core.Services;

namespace GlassLedge.Tests;

public sealed class WidgetSummaryTests
{
    [Theory]
    [InlineData(WidgetSize.Small, "Small")]
    [InlineData(WidgetSize.Medium, "Medium")]
    [InlineData(WidgetSize.Large, "Large")]
    [InlineData(WidgetSize.ExtraLarge, "Extra large")]
    public void SizeLabel_MatchesTheMenus(WidgetSize size, string expected)
    {
        Assert.Equal(expected, WidgetSummary.SizeLabel(size));
    }

    [Fact]
    public void Describe_ShowsFolderAndSize()
    {
        var widget = new FolderWindowSettings { FolderPath = @"C:\Users\me\Documents", Size = WidgetSize.Large };

        Assert.Equal(@"C:\Users\me\Documents · Large", WidgetSummary.Describe(widget));
    }

    [Fact]
    public void Describe_SaysWhenCollapsed()
    {
        var widget = new FolderWindowSettings { FolderPath = @"D:\Projects", Size = WidgetSize.Small, IsCollapsed = true };

        Assert.Equal(@"D:\Projects · Small · collapsed", WidgetSummary.Describe(widget));
    }

    [Fact]
    public void DescribePlugin_AddsTheSizeOnlyWhenThePluginHasOne()
    {
        Assert.Equal("Clock plugin · Medium", WidgetSummary.DescribePlugin("Clock", WidgetSize.Medium));
        Assert.Equal("Search box plugin", WidgetSummary.DescribePlugin("Search box", null));
    }

    [Theory]
    [InlineData(0, 0, false, "No panes yet")]
    [InlineData(1, 0, false, "1 folder pane")]
    [InlineData(3, 1, false, "3 folder panes · 1 plugin pane")]
    [InlineData(0, 2, false, "2 plugin panes")]
    [InlineData(2, 0, true, "2 folder panes · all hidden")]
    public void CountLine_CountsEachKindAndSaysWhenHidden(int folders, int plugins, bool hidden, string expected)
    {
        Assert.Equal(expected, WidgetSummary.CountLine(folders, plugins, hidden));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("not a colour")]
    public void DescribeColor_NoOrUnreadableColour_FollowsWindows(string? value)
    {
        Assert.Equal("Glass, follows Windows", WidgetSummary.DescribeColor(value));
    }

    [Theory]
    [InlineData("#B82B3080", "#2B3080 at 72%")]
    [InlineData("#FFFF6F5E", "#FF6F5E at 100%")]
    [InlineData("#802B3080", "#2B3080 at 50%")]
    public void DescribeColor_ShowsColourAndOpacity(string value, string expected)
    {
        Assert.Equal(expected, WidgetSummary.DescribeColor(value));
    }
}
