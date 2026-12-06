using GlassLedge.Plugins.GoogleTasks;

namespace GlassLedge.Plugins.Tests.GoogleTasks;

/// <summary>An in-memory Google: lists and tasks in dictionaries, every call completing at once.</summary>
internal sealed class FakeTasksBackend : ITasksBackend
{
    private int _nextId;

    public AccountState State { get; set; } = AccountState.SignedIn;

    public event EventHandler? StateChanged;

    public List<TaskListInfo> Lists { get; } = [new("L1", "My Tasks"), new("L2", "Work")];

    public Dictionary<string, List<TaskItem>> Tasks { get; } = new() { ["L1"] = [], ["L2"] = [] };

    /// <summary>When set, the next data call throws it (once).</summary>
    public Exception? FailNext { get; set; }

    /// <summary>What sign-in should do: null succeeds.</summary>
    public Exception? SignInFailure { get; set; }

    public List<Uri> BrowserOpened { get; } = [];

    public void SetState(AccountState state)
    {
        State = state;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public bool ImportClient(string clientJson, out string? error)
    {
        var ok = ClientSecrets.TryParse(clientJson, out error) is not null;
        if (ok)
        {
            SetState(AccountState.SignedOut);
        }

        return ok;
    }

    public void ForgetClient() => SetState(AccountState.NeedsSetup);

    public Task SignInAsync(Func<Uri, bool> openBrowser, CancellationToken ct)
    {
        openBrowser(new Uri("https://accounts.google.com/o/oauth2/v2/auth?fake"));
        if (SignInFailure is { } failure)
        {
            return Task.FromException(failure);
        }

        SetState(AccountState.SignedIn);
        return Task.CompletedTask;
    }

    public Task SignOutAsync()
    {
        SetState(AccountState.SignedOut);
        return Task.CompletedTask;
    }

    public Task<IReadOnlyList<TaskListInfo>> GetListsAsync(CancellationToken ct) =>
        Call<IReadOnlyList<TaskListInfo>>(() => [.. Lists]);

    public Task<IReadOnlyList<TaskItem>> GetTasksAsync(string listId, CancellationToken ct) =>
        Call<IReadOnlyList<TaskItem>>(() => [.. Tasks[listId]]);

    public Task<TaskItem> AddTaskAsync(string listId, string title, string? parentId, CancellationToken ct) => Call(() =>
    {
        // Like Google: a new task goes first among its siblings.
        var task = new TaskItem("n" + _nextId++, title, null, false, null, parentId, "0000" + (100 - _nextId));
        Tasks[listId].Add(task);
        return task;
    });

    public Task<TaskItem> UpdateTaskAsync(string listId, TaskItem task, CancellationToken ct) => Call(() =>
    {
        var list = Tasks[listId];
        list[list.FindIndex(t => t.Id == task.Id)] = task;
        return task;
    });

    public Task DeleteTaskAsync(string listId, string taskId, CancellationToken ct) => Call(() =>
    {
        Tasks[listId].RemoveAll(t => t.Id == taskId || t.ParentId == taskId);
        return true;
    });

    public Task<TaskListInfo> CreateListAsync(string title, CancellationToken ct) => Call(() =>
    {
        var list = new TaskListInfo("L" + (Lists.Count + 1), title);
        Lists.Add(list);
        Tasks[list.Id] = [];
        return list;
    });

    private Task<T> Call<T>(Func<T> work)
    {
        if (FailNext is { } failure)
        {
            FailNext = null;
            return Task.FromException<T>(failure);
        }

        return Task.FromResult(work());
    }
}
