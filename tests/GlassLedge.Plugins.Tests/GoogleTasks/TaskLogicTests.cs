using System.Globalization;
using GlassLedge.Plugins.GoogleTasks;

namespace GlassLedge.Plugins.Tests.GoogleTasks;

public sealed class TaskTreeTests
{
    private static TaskItem T(string id, string position, string? parent = null, bool done = false) =>
        new(id, id, null, done, null, parent, position);

    [Fact]
    public void Flatten_PutsSubtasksUnderTheirParentInPositionOrder()
    {
        var tasks = new[]
        {
            T("b", "00002"),
            T("b2", "00002", parent: "b"),
            T("a", "00001"),
            T("b1", "00001", parent: "b"),
        };

        var rows = TaskTree.Flatten(tasks, showCompleted: true);

        Assert.Equal(["a", "b", "b1", "b2"], rows.Select(r => r.Task.Id));
        Assert.Equal([0, 0, 1, 1], rows.Select(r => r.Depth));
    }

    [Fact]
    public void Flatten_HidesCompletedTasksAndTheSubtasksOfCompletedParents()
    {
        var tasks = new[]
        {
            T("a", "1", done: true),
            T("a1", "1", parent: "a"),
            T("b", "2"),
            T("b1", "1", parent: "b", done: true),
            T("b2", "2", parent: "b"),
        };

        var rows = TaskTree.Flatten(tasks, showCompleted: false);

        Assert.Equal(["b", "b2"], rows.Select(r => r.Task.Id));
    }

    [Fact]
    public void Flatten_ShowsAnOrphanedSubtaskAtTheTopLevel()
    {
        var rows = TaskTree.Flatten([T("x", "1", parent: "gone")], showCompleted: false);

        var row = Assert.Single(rows);
        Assert.Equal(0, row.Depth);
    }

    [Fact]
    public void CountOpen_CountsOnlyTasksStillToDo()
    {
        Assert.Equal(2, TaskTree.CountOpen([T("a", "1"), T("b", "2", done: true), T("c", "3")]));
    }
}

public sealed class DueTextTests
{
    private static readonly DateOnly Today = new(2026, 12, 6); // a Sunday
    private static readonly CultureInfo En = CultureInfo.GetCultureInfo("en-US");

    [Theory]
    [InlineData(0, "Today")]
    [InlineData(1, "Tomorrow")]
    [InlineData(2, "Tuesday")]
    [InlineData(6, "Saturday")]
    [InlineData(7, "December 13")]
    [InlineData(-3, "Overdue · December 3")]
    public void Describe_ReadsRelativeToToday(int days, string expected)
    {
        Assert.Equal(expected, DueText.Describe(Today.AddDays(days), Today, En));
    }

    [Fact]
    public void Describe_AddsTheYearOnlyWhenItIsNotThisYear()
    {
        Assert.Equal("January 2, 2027", DueText.Describe(new DateOnly(2027, 1, 2), Today, En));
    }

    [Fact]
    public void Describe_IsNullWithoutADueDate()
    {
        Assert.Null(DueText.Describe(null, Today, En));
    }

    [Fact]
    public void IsOverdue_OnlyForPastDates()
    {
        Assert.True(DueText.IsOverdue(Today.AddDays(-1), Today));
        Assert.False(DueText.IsOverdue(Today, Today));
        Assert.False(DueText.IsOverdue(null, Today));
    }
}

public sealed class ClientSecretsTests
{
    [Fact]
    public void TryParse_ReadsADesktopClientFile()
    {
        const string json = """
            {"installed":{"client_id":"123.apps.googleusercontent.com","project_id":"p","client_secret":"GOCSPX-abc",
             "redirect_uris":["http://localhost"]}}
            """;

        var client = ClientSecrets.TryParse(json, out var error);

        Assert.Null(error);
        Assert.Equal(new ClientSecrets("123.apps.googleusercontent.com", "GOCSPX-abc"), client);
    }

    [Fact]
    public void TryParse_RefusesAWebClientAndSaysWhy()
    {
        var client = ClientSecrets.TryParse("""{"web":{"client_id":"x","client_secret":"y"}}""", out var error);

        Assert.Null(client);
        Assert.Contains("Desktop app", error);
    }

    [Theory]
    [InlineData("not json")]
    [InlineData("[]")]
    [InlineData("""{"installed":{"client_id":"x"}}""")]
    public void TryParse_RefusesAnythingElse(string json)
    {
        Assert.Null(ClientSecrets.TryParse(json, out var error));
        Assert.False(string.IsNullOrEmpty(error));
    }
}
