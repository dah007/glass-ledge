namespace GlassLedge.Plugins.GoogleTasks;

/// <summary>Where the widget is in getting connected.</summary>
internal enum AccountState
{
    /// <summary>No OAuth client yet: the person needs to choose their client file (see README.md).</summary>
    NeedsSetup,

    /// <summary>A client is set up but nobody is signed in.</summary>
    SignedOut,

    /// <summary>Signed in; the Tasks calls work.</summary>
    SignedIn,
}

/// <summary>
/// Everything the widget's view needs from Google, as one interface so the view can be tested against a
/// fake (tests/GlassLedge.Plugins.Tests) without a network or an account. The real one is
/// <see cref="GoogleTasksBackend"/>.
/// </summary>
internal interface ITasksBackend
{
    /// <summary>Where the account is in getting connected. Shared by every widget.</summary>
    AccountState State { get; }

    /// <summary>Raised when <see cref="State"/> changes, possibly from another widget's sign-in or sign-out.</summary>
    event EventHandler? StateChanged;

    /// <summary>Stores the person's OAuth client from the JSON file Google Cloud Console gave them.</summary>
    /// <returns>False, with a message in <paramref name="error"/>, when the file isn't a usable client.</returns>
    bool ImportClient(string clientJson, out string? error);

    /// <summary>Forgets the OAuth client and any sign-in, back to the setup screen.</summary>
    void ForgetClient();

    /// <summary>
    /// Signs in through the browser: opens Google's page with <paramref name="openBrowser"/> and waits for
    /// the person to finish there.
    /// </summary>
    Task SignInAsync(Func<Uri, bool> openBrowser, CancellationToken ct);

    /// <summary>Signs out of every widget, and asks Google to forget the grant.</summary>
    Task SignOutAsync();

    /// <summary>The person's task lists.</summary>
    Task<IReadOnlyList<TaskListInfo>> GetListsAsync(CancellationToken ct);

    /// <summary>A list's tasks, completed ones included.</summary>
    Task<IReadOnlyList<TaskItem>> GetTasksAsync(string listId, CancellationToken ct);

    /// <summary>Adds a task, or a subtask of <paramref name="parentId"/>.</summary>
    Task<TaskItem> AddTaskAsync(string listId, string title, string? parentId, CancellationToken ct);

    /// <summary>Saves a task's title, notes, due date and completed state.</summary>
    Task<TaskItem> UpdateTaskAsync(string listId, TaskItem task, CancellationToken ct);

    /// <summary>Deletes a task.</summary>
    Task DeleteTaskAsync(string listId, string taskId, CancellationToken ct);

    /// <summary>Makes a new list.</summary>
    Task<TaskListInfo> CreateListAsync(string title, CancellationToken ct);
}
