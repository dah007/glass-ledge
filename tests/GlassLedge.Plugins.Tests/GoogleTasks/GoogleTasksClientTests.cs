using System.Net;
using System.Net.Http;
using System.Text.Json;
using GlassLedge.Plugins.GoogleTasks;

namespace GlassLedge.Plugins.Tests.GoogleTasks;

public sealed class GoogleTasksClientTests
{
    private readonly FakeHttpHandler _handler = new();
    private readonly List<bool> _tokenRequests = [];

    private GoogleTasksClient Client() => new(new HttpClient(_handler), (force, _) =>
    {
        _tokenRequests.Add(force);
        return Task.FromResult(force ? "fresh" : "cached");
    });

    [Fact]
    public async Task GetListsAsync_FollowsPagesAndSendsTheToken()
    {
        _handler.Respond(HttpStatusCode.OK, """{"items":[{"id":"L1","title":"My Tasks"}],"nextPageToken":"p2"}""");
        _handler.Respond(HttpStatusCode.OK, """{"items":[{"id":"L2","title":"Work"}]}""");

        var lists = await Client().GetListsAsync(default);

        Assert.Equal([new TaskListInfo("L1", "My Tasks"), new TaskListInfo("L2", "Work")], lists);
        Assert.Equal("Bearer cached", _handler.Requests[0].Authorization);
        Assert.Equal("https://tasks.googleapis.com/tasks/v1/users/@me/lists?maxResults=100", _handler.Requests[0].Uri.AbsoluteUri);
        Assert.EndsWith("&pageToken=p2", _handler.Requests[1].Uri.AbsoluteUri);
    }

    [Fact]
    public async Task GetTasksAsync_AsksForCompletedAndHiddenTasksAndSkipsDeletedOnes()
    {
        _handler.Respond(HttpStatusCode.OK, """
            {"items":[
              {"id":"t1","title":"Buy milk","status":"needsAction","position":"001","due":"2026-12-24T00:00:00.000Z","notes":"2%"},
              {"id":"t2","title":"Done","status":"completed","position":"002","hidden":true,"parent":"t1"},
              {"id":"t3","title":"Gone","status":"needsAction","position":"003","deleted":true}
            ]}
            """);

        var tasks = await Client().GetTasksAsync("L 1", default);

        Assert.Equal(
            [
                new TaskItem("t1", "Buy milk", "2%", false, new DateOnly(2026, 12, 24), null, "001"),
                new TaskItem("t2", "Done", null, true, null, "t1", "002"),
            ],
            tasks);
        var query = _handler.Requests[0].Uri.Query;
        Assert.Contains("showCompleted=true", query);
        Assert.Contains("showHidden=true", query);
        Assert.Contains("/lists/L%201/tasks", _handler.Requests[0].Uri.AbsoluteUri);
    }

    [Fact]
    public async Task AddTaskAsync_PostsTheTitleAndParent()
    {
        _handler.Respond(HttpStatusCode.OK, """{"id":"new","title":"Sub","status":"needsAction","parent":"p","position":"0"}""");

        var task = await Client().AddTaskAsync("L1", "Sub", "p", default);

        Assert.Equal("new", task.Id);
        var request = Assert.Single(_handler.Requests);
        Assert.Equal(HttpMethod.Post, request.Method);
        Assert.EndsWith("/lists/L1/tasks?parent=p", request.Uri.AbsoluteUri);
        using var body = JsonDocument.Parse(request.Body);
        Assert.Equal("Sub", body.RootElement.GetProperty("title").GetString());
    }

    [Fact]
    public async Task UpdateTaskAsync_PatchesAndClearsCompletionWhenReopening()
    {
        _handler.Respond(HttpStatusCode.OK, """{"id":"t1","title":"x","status":"needsAction"}""");
        var task = new TaskItem("t1", "x", null, false, new DateOnly(2026, 1, 2), null, "0");

        await Client().UpdateTaskAsync("L1", task, default);

        var request = Assert.Single(_handler.Requests);
        Assert.Equal(HttpMethod.Patch, request.Method);
        using var body = JsonDocument.Parse(request.Body);
        var root = body.RootElement;
        Assert.Equal("needsAction", root.GetProperty("status").GetString());
        Assert.Equal("2026-01-02T00:00:00.000Z", root.GetProperty("due").GetString());
        Assert.Equal(JsonValueKind.Null, root.GetProperty("completed").ValueKind);
        Assert.Equal(JsonValueKind.Null, root.GetProperty("notes").ValueKind);
    }

    [Fact]
    public void ToPatch_DoesNotSendCompletedWhenCheckingOff()
    {
        var patch = GoogleTasksClient.ToPatch(new TaskItem("t", "x", "n", true, null, null, "0"));

        Assert.Equal("completed", (string?)patch["status"]);
        Assert.False(patch.ContainsKey("completed"));
    }

    [Fact]
    public async Task A401_RefreshesTheTokenOnceAndRetries()
    {
        _handler.Respond(HttpStatusCode.Unauthorized, "{}");
        _handler.Respond(HttpStatusCode.OK, """{"items":[]}""");

        await Client().GetListsAsync(default);

        Assert.Equal([false, true], _tokenRequests);
        Assert.Equal("Bearer fresh", _handler.Requests[1].Authorization);
    }

    [Fact]
    public async Task DeleteTaskAsync_SendsADelete()
    {
        _handler.Respond(HttpStatusCode.NoContent, "");

        await Client().DeleteTaskAsync("L1", "t1", default);

        Assert.Equal(HttpMethod.Delete, Assert.Single(_handler.Requests).Method);
    }

    [Fact]
    public async Task ErrorsBecomeReadableMessages()
    {
        _handler.Respond(HttpStatusCode.Forbidden,
            """{"error":{"code":403,"message":"Google Tasks API has not been used...","status":"PERMISSION_DENIED","details":[{"reason":"SERVICE_DISABLED"}]}}""");

        var ex = await Assert.ThrowsAsync<TasksApiException>(() => Client().GetListsAsync(default));

        Assert.Contains("Enable it in Google Cloud Console", ex.Message);
    }

    [Fact]
    public void ErrorFrom_UsesGooglesMessageOrTheStatus()
    {
        Assert.Equal("Google Tasks: Bad thing", GoogleTasksClient.ErrorFrom(HttpStatusCode.BadRequest, """{"error":{"message":"Bad thing"}}""").Message);
        Assert.Equal("Google Tasks answered 500.", GoogleTasksClient.ErrorFrom(HttpStatusCode.InternalServerError, "oops").Message);
        Assert.Contains("no longer exists", GoogleTasksClient.ErrorFrom(HttpStatusCode.NotFound, "").Message);
    }

    [Theory]
    [InlineData("2026-12-24T00:00:00.000Z", 2026, 12, 24)]
    [InlineData("2026-01-05", 2026, 1, 5)]
    public void ParseDue_TakesTheDatePart(string value, int y, int m, int d)
    {
        Assert.Equal(new DateOnly(y, m, d), GoogleTasksClient.ParseDue(value));
    }

    [Fact]
    public void ParseDue_IsNullForNothingOrNonsense()
    {
        Assert.Null(GoogleTasksClient.ParseDue(null));
        Assert.Null(GoogleTasksClient.ParseDue("tomorrow!!"));
    }
}
