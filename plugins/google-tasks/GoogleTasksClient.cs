using System.Globalization;
using System.Net;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace GlassLedge.Plugins.GoogleTasks;

/// <summary>A Tasks API call that failed, with a message fit to show the person.</summary>
internal sealed class TasksApiException(string message, HttpStatusCode? status = null) : Exception(message)
{
    /// <summary>The HTTP status Google answered with, when there was an answer.</summary>
    internal HttpStatusCode? Status { get; } = status;
}

/// <summary>
/// The handful of Google Tasks API v1 calls the widget makes, over plain <see cref="HttpClient"/>.
/// Reference: https://developers.google.com/workspace/tasks/reference/rest
/// <para>
/// Every call asks <c>accessToken</c> for a token; if Google answers 401 (the token was revoked or expired
/// early) it asks once more with <c>forceRefresh: true</c> and retries, so a stale token never surfaces as
/// an error.
/// </para>
/// </summary>
/// <param name="http">Shared by every widget; the plugin makes one.</param>
/// <param name="accessToken">Returns a current access token; <c>true</c> forces a refresh first.</param>
internal sealed class GoogleTasksClient(HttpClient http, Func<bool, CancellationToken, Task<string>> accessToken)
{
    /// <summary>The root every call's address is relative to.</summary>
    internal const string BaseUri = "https://tasks.googleapis.com/tasks/v1/";

    /// <summary>All the person's task lists, in Google's order.</summary>
    internal async Task<IReadOnlyList<TaskListInfo>> GetListsAsync(CancellationToken ct)
    {
        var lists = new List<TaskListInfo>();
        string? page = null;
        do
        {
            var url = "users/@me/lists?maxResults=100" + PageParam(page);
            using var doc = JsonDocument.Parse(await SendAsync(HttpMethod.Get, url, null, ct).ConfigureAwait(false));
            if (doc.RootElement.TryGetProperty("items", out var items))
            {
                lists.AddRange(items.EnumerateArray().Select(ParseList));
            }

            page = NextPage(doc.RootElement);
        }
        while (page is not null);

        return lists;
    }

    /// <summary>
    /// Every task in a list, completed ones included. <c>showHidden=true</c> is needed for those: tasks
    /// checked off in Google's own apps come back marked hidden.
    /// </summary>
    internal async Task<IReadOnlyList<TaskItem>> GetTasksAsync(string listId, CancellationToken ct)
    {
        var tasks = new List<TaskItem>();
        string? page = null;
        do
        {
            var url = $"lists/{Esc(listId)}/tasks?maxResults=100&showCompleted=true&showHidden=true" + PageParam(page);
            using var doc = JsonDocument.Parse(await SendAsync(HttpMethod.Get, url, null, ct).ConfigureAwait(false));
            if (doc.RootElement.TryGetProperty("items", out var items))
            {
                tasks.AddRange(items.EnumerateArray()
                    .Where(t => !(t.TryGetProperty("deleted", out var d) && d.ValueKind == JsonValueKind.True))
                    .Select(ParseTask));
            }

            page = NextPage(doc.RootElement);
        }
        while (page is not null);

        return tasks;
    }

    /// <summary>Adds a task at the top of the list, or at the top of <paramref name="parentId"/>'s subtasks.</summary>
    internal async Task<TaskItem> AddTaskAsync(string listId, string title, string? parentId, CancellationToken ct)
    {
        var url = $"lists/{Esc(listId)}/tasks" + (parentId is null ? "" : $"?parent={Esc(parentId)}");
        var body = new JsonObject { ["title"] = title, ["status"] = "needsAction" };
        using var doc = JsonDocument.Parse(await SendAsync(HttpMethod.Post, url, body, ct).ConfigureAwait(false));
        return ParseTask(doc.RootElement);
    }

    /// <summary>Saves a task's title, notes, due date and done/not done state.</summary>
    internal async Task<TaskItem> UpdateTaskAsync(string listId, TaskItem task, CancellationToken ct)
    {
        var url = $"lists/{Esc(listId)}/tasks/{Esc(task.Id)}";
        using var doc = JsonDocument.Parse(
            await SendAsync(HttpMethod.Patch, url, ToPatch(task), ct).ConfigureAwait(false));
        return ParseTask(doc.RootElement);
    }

    /// <summary>Deletes a task (and, on Google's side, its subtasks).</summary>
    internal Task DeleteTaskAsync(string listId, string taskId, CancellationToken ct) =>
        SendAsync(HttpMethod.Delete, $"lists/{Esc(listId)}/tasks/{Esc(taskId)}", null, ct);

    /// <summary>Makes a new, empty list.</summary>
    internal async Task<TaskListInfo> CreateListAsync(string title, CancellationToken ct)
    {
        using var doc = JsonDocument.Parse(
            await SendAsync(HttpMethod.Post, "users/@me/lists", new JsonObject { ["title"] = title }, ct).ConfigureAwait(false));
        return ParseList(doc.RootElement);
    }

    /// <summary>
    /// The PATCH body for <see cref="UpdateTaskAsync"/>. Nulls are sent on purpose: they clear the notes or
    /// due date, and <c>completed: null</c> is how a reopened task loses its completion time.
    /// </summary>
    internal static JsonObject ToPatch(TaskItem task)
    {
        var body = new JsonObject
        {
            ["title"] = task.Title,
            ["notes"] = task.Notes,
            ["status"] = task.IsCompleted ? "completed" : "needsAction",
            ["due"] = task.Due is { } due ? FormatDue(due) : null,
        };
        if (!task.IsCompleted)
        {
            body["completed"] = null;
        }

        return body;
    }

    /// <summary>A due date as the API wants it: RFC 3339 at midnight UTC (the time part is ignored by Google).</summary>
    internal static string FormatDue(DateOnly due) =>
        due.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) + "T00:00:00.000Z";

    /// <summary>Reads one task resource.</summary>
    internal static TaskItem ParseTask(JsonElement e) => new(
        Id: e.GetProperty("id").GetString()!,
        Title: Str(e, "title") ?? "",
        Notes: Str(e, "notes"),
        IsCompleted: Str(e, "status") == "completed",
        Due: ParseDue(Str(e, "due")),
        ParentId: Str(e, "parent"),
        Position: Str(e, "position") ?? "");

    /// <summary>Reads one task list resource.</summary>
    internal static TaskListInfo ParseList(JsonElement e) =>
        new(e.GetProperty("id").GetString()!, Str(e, "title") ?? "(untitled list)");

    /// <summary>Takes the date part of the API's RFC 3339 due timestamp.</summary>
    internal static DateOnly? ParseDue(string? value) =>
        value is { Length: >= 10 } &&
        DateOnly.TryParseExact(value[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date)
            ? date
            : null;

    /// <summary>
    /// Turns a failed answer into words. The one setup mistake almost everyone makes, forgetting to enable
    /// the Tasks API in their Cloud project, gets a message that says exactly that.
    /// </summary>
    internal static TasksApiException ErrorFrom(HttpStatusCode status, string body)
    {
        if (body.Contains("SERVICE_DISABLED", StringComparison.Ordinal) ||
            body.Contains("accessNotConfigured", StringComparison.Ordinal))
        {
            return new TasksApiException(
                "The Google Tasks API is turned off for your OAuth client's project. Enable it in Google Cloud Console, then refresh.",
                status);
        }

        if (status == HttpStatusCode.NotFound)
        {
            return new TasksApiException("That list or task no longer exists. Refreshing should fix it.", status);
        }

        string? message = null;
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.TryGetProperty("error", out var error) && error.ValueKind == JsonValueKind.Object)
            {
                message = Str(error, "message");
            }
        }
        catch (JsonException)
        {
            // Not JSON; use the status code alone.
        }

        return new TasksApiException(
            message is null ? $"Google Tasks answered {(int)status}." : $"Google Tasks: {message}", status);
    }

    private async Task<string> SendAsync(HttpMethod method, string relativeUrl, JsonNode? body, CancellationToken ct)
    {
        var token = await accessToken(false, ct).ConfigureAwait(false);
        using (var first = await SendOnceAsync(method, relativeUrl, body, token, ct).ConfigureAwait(false))
        {
            if (first.StatusCode != HttpStatusCode.Unauthorized)
            {
                return await ReadOrThrowAsync(first, ct).ConfigureAwait(false);
            }
        }

        token = await accessToken(true, ct).ConfigureAwait(false);
        using var second = await SendOnceAsync(method, relativeUrl, body, token, ct).ConfigureAwait(false);
        return await ReadOrThrowAsync(second, ct).ConfigureAwait(false);
    }

    private Task<HttpResponseMessage> SendOnceAsync(
        HttpMethod method, string relativeUrl, JsonNode? body, string token, CancellationToken ct)
    {
        var request = new HttpRequestMessage(method, new Uri(new Uri(BaseUri), relativeUrl));
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        if (body is not null)
        {
            request.Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json");
        }

        return http.SendAsync(request, ct);
    }

    private static async Task<string> ReadOrThrowAsync(HttpResponseMessage response, CancellationToken ct)
    {
        var text = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        return response.IsSuccessStatusCode ? text : throw ErrorFrom(response.StatusCode, text);
    }

    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static string? NextPage(JsonElement root) => Str(root, "nextPageToken");

    private static string PageParam(string? page) => page is null ? "" : "&pageToken=" + Esc(page);

    private static string Esc(string s) => Uri.EscapeDataString(s);
}
