using System.IO;
using System.Net.Http;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Threading;
using GlassLedge.PluginApi;
using Microsoft.Win32;

namespace GlassLedge.Plugins.GoogleTasks;

/// <summary>Which of the widget's screens is showing.</summary>
internal enum TasksScreen
{
    /// <summary>No OAuth client yet: "choose your client file".</summary>
    Setup,

    /// <summary>Client set up, nobody signed in (or a sign-in is waiting on the browser).</summary>
    SignIn,

    /// <summary>The list of tasks.</summary>
    Tasks,

    /// <summary>Editing one task.</summary>
    Editor,
}

/// <summary>
/// The contents of one Google Tasks widget, built in code like the Search box. Four screens share the space
/// (<see cref="TasksScreen"/>); only one is visible at a time.
/// <para>
/// Every call to Google goes through <see cref="RunAsync"/>, which turns any failure into a line in the status
/// bar. That matters: these calls start from event handlers, and an exception escaping one would take the whole
/// app down, which a plugin must never do (see CLAUDE.md, "A broken plugin must never take the app down").
/// </para>
/// </summary>
internal sealed class TasksView : Grid
{
    /// <summary>How often an idle widget re-reads its list, to pick up changes made in Gmail, Calendar or a phone.</summary>
    internal static readonly TimeSpan AutoRefreshInterval = TimeSpan.FromMinutes(3);

    private const string GoogleTasksWebUrl = "https://tasks.google.com/";
    private const string SetupGuideUrl = "https://github.com/dah007/glass-ledge/blob/main/plugins/google-tasks/README.md";

    private readonly IWidgetContext _context;
    private readonly ITasksBackend _backend;
    private readonly PluginStorage? _storage;
    private readonly CancellationTokenSource _closed = new();
    private readonly DispatcherTimer _timer;

    private readonly FrameworkElement _setupScreen;
    private readonly FrameworkElement _signInScreen;
    private readonly FrameworkElement _tasksScreen;
    private readonly FrameworkElement _editorScreen;
    private readonly TextBlock _addHint;
    private readonly StackPanel _rowsPanel;
    private readonly StackPanel _subtaskRow;

    private WidgetPrefs _prefs;
    private List<TaskItem> _tasks = [];
    private CancellationTokenSource? _signIn;
    private bool _namingNewList;
    private bool _deleteArmed;
    private int _busy;

    internal TasksView(IWidgetContext context, ITasksBackend backend, PluginStorage? storage)
    {
        _context = context ?? throw new ArgumentNullException(nameof(context));
        _backend = backend ?? throw new ArgumentNullException(nameof(backend));
        _storage = storage;
        _prefs = storage?.LoadPrefs(context.WidgetId) ?? new WidgetPrefs();

        Resources.MergedDictionaries.Add(TasksStyles.Create());
        Margin = new Thickness(10);

        // ----- Setup screen -----
        SetupMessage = Caption("");
        var chooseFile = MakeButton("Choose client file…", "Choose your Google OAuth client file");
        chooseFile.Click += (_, _) => ChooseClientFile();
        var guide = MakeButton("Setup guide", "Open the setup guide in your browser");
        guide.Click += (_, _) => _context.TryOpenUri(new Uri(SetupGuideUrl));
        _setupScreen = Centered(
            Heading("Connect Google Tasks"),
            Caption("Create a \"Desktop app\" OAuth client in Google Cloud Console, download its JSON file, and choose it here. The setup guide walks you through it."),
            Buttons(chooseFile, guide),
            SetupMessage);

        // ----- Sign-in screen -----
        SignInMessage = Caption("");
        SignInButton = MakeButton("Sign in with Google", "Sign in with Google");
        SignInButton.Click += (_, _) => _ = SignInAsync();
        CancelSignInButton = MakeButton("Cancel", "Cancel signing in");
        CancelSignInButton.Visibility = Visibility.Collapsed;
        CancelSignInButton.Click += (_, _) => _signIn?.Cancel();
        var changeClient = MakeButton("Use another client", "Choose a different OAuth client file");
        changeClient.Click += (_, _) => _backend.ForgetClient();
        _signInScreen = Centered(
            Heading("Google Tasks"),
            Caption("Sign in to see and edit your to-do lists. Your browser opens Google's sign-in page."),
            Buttons(SignInButton, CancelSignInButton),
            SignInMessage,
            Buttons(changeClient));

        // ----- Tasks screen -----
        var tasks = new Grid();
        tasks.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        tasks.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
        tasks.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
        tasks.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

        var header = new Grid { Margin = new Thickness(0, 0, 0, 6) };
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        header.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        ListButton = new Button { Style = StyleFor(TasksStyles.FlatButtonKey), FontSize = 15, FontWeight = FontWeights.SemiBold };
        AutomationProperties.SetName(ListButton, "Choose a task list");
        ListButton.Click += (_, _) => OpenListMenu();
        header.Children.Add(ListButton);
        var refresh = IconButton("↻", "Refresh");
        refresh.Click += (_, _) => _ = LoadAsync();
        SetColumn(refresh, 1);
        header.Children.Add(refresh);
        var more = IconButton("⋯", "More options");
        more.Click += (_, _) => OpenMoreMenu((Button)more);
        SetColumn(more, 2);
        header.Children.Add(more);
        tasks.Children.Add(header);

        var add = new Grid { Margin = new Thickness(0, 0, 0, 6) };
        AddBox = new TextBox { Style = StyleFor(TasksStyles.TextBoxKey), MaxLength = 1024 };
        AutomationProperties.SetName(AddBox, "Add a task");
        AddBox.KeyDown += OnAddBoxKeyDown;
        AddBox.TextChanged += (_, _) => UpdateAddHint();
        add.Children.Add(AddBox);
        _addHint = new TextBlock
        {
            Text = "Add a task",
            Margin = new Thickness(12, 0, 0, 0),
            VerticalAlignment = VerticalAlignment.Center,
            IsHitTestVisible = false,
            FontSize = 13,
        };
        PluginTheme.Bind(_addHint, TextBlock.ForegroundProperty, PluginTheme.SecondaryText);
        add.Children.Add(_addHint);
        SetRow(add, 1);
        tasks.Children.Add(add);

        _rowsPanel = new StackPanel();
        var scroller = new ScrollViewer
        {
            Content = _rowsPanel,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false,
        };
        SetRow(scroller, 2);
        tasks.Children.Add(scroller);

        StatusText = Caption("");
        StatusText.Margin = new Thickness(4, 6, 4, 0);
        StatusText.TextAlignment = TextAlignment.Left;
        SetRow(StatusText, 3);
        tasks.Children.Add(StatusText);
        _tasksScreen = tasks;

        // ----- Editor screen -----
        var editor = new Grid();
        for (var i = 0; i < 7; i++)
        {
            editor.RowDefinitions.Add(new RowDefinition { Height = i == 2 ? new GridLength(1, GridUnitType.Star) : GridLength.Auto });
        }

        EditTitle = new TextBox { Style = StyleFor(TasksStyles.TextBoxKey), MaxLength = 1024, Margin = new Thickness(0, 0, 0, 6) };
        AutomationProperties.SetName(EditTitle, "Title");
        editor.Children.Add(EditTitle);
        var notesLabel = Caption("Notes");
        notesLabel.TextAlignment = TextAlignment.Left;
        SetRow(notesLabel, 1);
        editor.Children.Add(notesLabel);
        EditNotes = new TextBox { Style = StyleFor(TasksStyles.NotesBoxKey), MaxLength = 8192, Margin = new Thickness(0, 2, 0, 6) };
        AutomationProperties.SetName(EditNotes, "Notes");
        SetRow(EditNotes, 2);
        editor.Children.Add(EditNotes);

        var dueRow = new DockPanel { Margin = new Thickness(0, 0, 0, 6) };
        var dueLabel = Caption("Due");
        dueLabel.Margin = new Thickness(2, 0, 8, 0);
        dueLabel.VerticalAlignment = VerticalAlignment.Center;
        dueRow.Children.Add(dueLabel);
        EditDue = new DatePicker { SelectedDateFormat = DatePickerFormat.Short, VerticalContentAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName(EditDue, "Due date");
        var clearDue = IconButton("✕", "Clear the due date");
        clearDue.Click += (_, _) => EditDue.SelectedDate = null;
        DockPanel.SetDock(clearDue, Dock.Right);
        dueRow.Children.Add(clearDue);
        dueRow.Children.Add(EditDue);
        SetRow(dueRow, 3);
        editor.Children.Add(dueRow);

        _subtaskRow = new StackPanel { Margin = new Thickness(0, 0, 0, 6) };
        var subtaskInput = new Grid();
        subtaskInput.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        subtaskInput.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        SubtaskBox = new TextBox { Style = StyleFor(TasksStyles.TextBoxKey), MaxLength = 1024 };
        AutomationProperties.SetName(SubtaskBox, "New subtask");
        SubtaskBox.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Enter)
            {
                e.Handled = true;
                _ = AddSubtaskAsync();
            }
        };
        subtaskInput.Children.Add(SubtaskBox);
        var addSubtask = MakeButton("Add subtask", "Add subtask");
        addSubtask.Margin = new Thickness(6, 0, 0, 0);
        addSubtask.Click += (_, _) => _ = AddSubtaskAsync();
        SetColumn(addSubtask, 1);
        subtaskInput.Children.Add(addSubtask);
        _subtaskRow.Children.Add(subtaskInput);
        SetRow(_subtaskRow, 4);
        editor.Children.Add(_subtaskRow);

        var save = MakeButton("Save", "Save the task");
        save.Click += (_, _) => _ = SaveEditAsync();
        var cancel = MakeButton("Cancel", "Discard changes");
        cancel.Click += (_, _) => CancelEdit();
        DeleteButton = MakeButton("Delete", "Delete the task");
        DeleteButton.Click += (_, _) => _ = DeleteEditingAsync();
        var editorButtons = Buttons(save, cancel, DeleteButton);
        editorButtons.HorizontalAlignment = HorizontalAlignment.Left;
        SetRow(editorButtons, 5);
        editor.Children.Add(editorButtons);
        EditorStatus = Caption("");
        EditorStatus.TextAlignment = TextAlignment.Left;
        SetRow(EditorStatus, 6);
        editor.Children.Add(EditorStatus);
        editor.KeyDown += (_, e) =>
        {
            if (e.Key == Key.Escape)
            {
                e.Handled = true;
                CancelEdit();
            }
        };
        _editorScreen = editor;

        Children.Add(_setupScreen);
        Children.Add(_signInScreen);
        Children.Add(_tasksScreen);
        Children.Add(_editorScreen);

        // ----- Lifetime -----
        _backend.StateChanged += OnBackendStateChanged;
        _timer = new DispatcherTimer { Interval = AutoRefreshInterval };
        _timer.Tick += (_, _) =>
        {
            if (Screen == TasksScreen.Tasks && _busy == 0 && AddBox.Text.Length == 0)
            {
                _ = LoadAsync(quiet: true);
            }
        };
        _timer.Start();
        _context.Closed += (_, _) =>
        {
            _timer.Stop();
            _closed.Cancel();
            _signIn?.Cancel();
            _backend.StateChanged -= OnBackendStateChanged;
        };

        ApplyState();
    }

    internal TasksScreen Screen { get; private set; }

    internal TextBlock SetupMessage { get; }

    internal TextBlock SignInMessage { get; }

    internal Button SignInButton { get; }

    internal Button CancelSignInButton { get; }

    internal Button ListButton { get; }

    internal TextBox AddBox { get; }

    internal TextBlock StatusText { get; }

    internal TextBox EditTitle { get; }

    internal TextBox EditNotes { get; }

    internal DatePicker EditDue { get; }

    internal TextBox SubtaskBox { get; }

    internal Button DeleteButton { get; }

    internal TextBlock EditorStatus { get; }

    /// <summary>The person's lists, as last loaded.</summary>
    internal IReadOnlyList<TaskListInfo> Lists { get; private set; } = [];

    /// <summary>The list being shown, or null before the lists load.</summary>
    internal TaskListInfo? CurrentList { get; private set; }

    /// <summary>The rows being drawn, in order.</summary>
    internal IReadOnlyList<TaskRowModel> Rows { get; private set; } = [];

    /// <summary>The task open in the editor, if any.</summary>
    internal TaskItem? Editing { get; private set; }

    /// <summary>Whether completed tasks are shown. Saved per widget.</summary>
    internal bool ShowCompleted => _prefs.ShowCompleted;

    /// <summary>What "today" is, for due dates. A seam for tests.</summary>
    internal Func<DateOnly> Today { get; set; } = () => DateOnly.FromDateTime(DateTime.Now);

    // ===================================================================================== Account

    /// <summary>Takes the OAuth client file's text (from the file picker, or a test).</summary>
    internal bool ImportClientJson(string json)
    {
        if (_backend.ImportClient(json, out var error))
        {
            SetupMessage.Text = "";
            return true;
        }

        SetupMessage.Text = error ?? "That file couldn't be used.";
        return false;
    }

    /// <summary>Signs in through the browser, then loads the lists.</summary>
    internal async Task SignInAsync()
    {
        _signIn?.Cancel();
        using var signIn = CancellationTokenSource.CreateLinkedTokenSource(_closed.Token);
        _signIn = signIn;
        SignInButton.IsEnabled = false;
        CancelSignInButton.Visibility = Visibility.Visible;
        SignInMessage.Text = "Finish signing in in your browser…";
        try
        {
            await _backend.SignInAsync(_context.TryOpenUri, signIn.Token);
            SignInMessage.Text = "";
        }
        catch (OperationCanceledException)
        {
            SignInMessage.Text = "";
        }
        catch (Exception ex)
        {
            // Everything, not just the expected failures: this runs from a click handler (see RunAsync).
            SignInMessage.Text = Describe(ex);
        }
        finally
        {
            if (_signIn == signIn)
            {
                _signIn = null;
            }

            SignInButton.IsEnabled = true;
            CancelSignInButton.Visibility = Visibility.Collapsed;
        }
    }

    /// <summary>Signs out (every widget follows, through <see cref="ITasksBackend.StateChanged"/>).</summary>
    internal Task SignOutAsync() => RunAsync(_backend.SignOutAsync);

    // ===================================================================================== Loading

    /// <summary>
    /// Reloads the lists and the current list's tasks. The list this widget showed last is kept if it still
    /// exists; otherwise the first list (Google's default, "My Tasks") is shown.
    /// </summary>
    internal Task LoadAsync(bool quiet = false) => RunAsync(async () =>
    {
        if (!quiet)
        {
            StatusText.Text = "Loading…";
        }

        Lists = await _backend.GetListsAsync(_closed.Token);
        CurrentList = Lists.FirstOrDefault(l => l.Id == _prefs.ListId) ?? Lists.FirstOrDefault();
        ListButton.Content = CurrentList is null ? "No lists" : CurrentList.Title + "  ▾";
        _tasks = CurrentList is null ? [] : [.. await _backend.GetTasksAsync(CurrentList.Id, _closed.Token)];
        Render();
        StatusText.Text = $"Updated {DateTime.Now:t}";
    });

    /// <summary>Switches this widget to another list, and remembers the choice.</summary>
    internal Task SelectListAsync(string listId)
    {
        SavePrefs(_prefs with { ListId = listId });
        return LoadAsync();
    }

    /// <summary>Makes a new list and switches to it.</summary>
    internal Task CreateListAsync(string title) => RunAsync(async () =>
    {
        var list = await _backend.CreateListAsync(title.Trim(), _closed.Token);
        SavePrefs(_prefs with { ListId = list.Id });
        await LoadAsync();
    });

    /// <summary>Shows or hides completed tasks, and remembers the choice.</summary>
    internal void SetShowCompleted(bool show)
    {
        SavePrefs(_prefs with { ShowCompleted = show });
        Render();
    }

    // ===================================================================================== Editing tasks

    /// <summary>Adds a task to the top of the current list (or a subtask, given its parent).</summary>
    internal Task AddTaskAsync(string title, string? parentId = null) => RunAsync(async () =>
    {
        if (CurrentList is not { } list || string.IsNullOrWhiteSpace(title))
        {
            return;
        }

        var created = await _backend.AddTaskAsync(list.Id, title.Trim(), parentId, _closed.Token);
        _tasks.Add(created);

        // Google puts a new task first; reload so its position (and its siblings' new ones) are exact.
        await LoadAsync(quiet: true);
    });

    /// <summary>
    /// Checks a task off, or back on. The row changes at once; if Google refuses, the list is reloaded so it
    /// shows what's really saved.
    /// </summary>
    internal Task SetCompletedAsync(TaskItem task, bool completed) => RunAsync(async () =>
    {
        if (CurrentList is not { } list)
        {
            return;
        }

        var changed = task with { IsCompleted = completed };
        Replace(changed);
        Render();
        try
        {
            Replace(await _backend.UpdateTaskAsync(list.Id, changed, _closed.Token));
        }
        catch
        {
            Replace(task);
            Render();
            throw;
        }

        Render();
    });

    /// <summary>Opens the editor on a task.</summary>
    internal void BeginEdit(TaskItem task)
    {
        Editing = task;
        EditTitle.Text = task.Title;
        EditNotes.Text = task.Notes ?? "";
        EditDue.SelectedDate = task.Due?.ToDateTime(TimeOnly.MinValue);
        SubtaskBox.Text = "";

        // Google Tasks allows one level of subtasks, so only a top-level task can have them added.
        _subtaskRow.Visibility = task.ParentId is null ? Visibility.Visible : Visibility.Collapsed;
        DisarmDelete();
        EditorStatus.Text = "";
        Show(TasksScreen.Editor);
        EditTitle.Focus();
    }

    /// <summary>Closes the editor without saving.</summary>
    internal void CancelEdit()
    {
        Editing = null;
        Show(TasksScreen.Tasks);
    }

    /// <summary>Saves the editor's title, notes and due date.</summary>
    internal async Task SaveEditAsync()
    {
        if (Editing is not { } task || CurrentList is not { } list)
        {
            return;
        }

        var notes = EditNotes.Text.Trim();
        var changed = task with
        {
            Title = EditTitle.Text.Trim(),
            Notes = notes.Length == 0 ? null : notes,
            Due = EditDue.SelectedDate is { } d ? DateOnly.FromDateTime(d) : null,
        };
        if (await TryInEditorAsync(async () => Replace(await _backend.UpdateTaskAsync(list.Id, changed, _closed.Token))))
        {
            CancelEdit();
            Render();
        }
    }

    /// <summary>
    /// Deletes the task in the editor. The first press only arms the button ("Really delete?"), so a slip
    /// doesn't lose a task; it works without a modal dialog, which would sit on top of the whole desktop.
    /// </summary>
    internal async Task DeleteEditingAsync()
    {
        if (Editing is not { } task || CurrentList is not { } list)
        {
            return;
        }

        if (!_deleteArmed)
        {
            _deleteArmed = true;
            DeleteButton.Content = "Really delete?";
            return;
        }

        if (await TryInEditorAsync(() => _backend.DeleteTaskAsync(list.Id, task.Id, _closed.Token)))
        {
            // Google deletes the subtasks too.
            _tasks.RemoveAll(t => t.Id == task.Id || t.ParentId == task.Id);
            CancelEdit();
            Render();
        }
    }

    /// <summary>Adds the subtask typed in the editor under the task being edited.</summary>
    internal async Task AddSubtaskAsync()
    {
        if (Editing is not { } parent || CurrentList is not { } list || string.IsNullOrWhiteSpace(SubtaskBox.Text))
        {
            return;
        }

        var title = SubtaskBox.Text.Trim();
        if (await TryInEditorAsync(async () => _tasks.Add(await _backend.AddTaskAsync(list.Id, title, parent.Id, _closed.Token))))
        {
            SubtaskBox.Text = "";
            EditorStatus.Text = $"Added “{title}”.";
            Render();
        }
    }

    // ===================================================================================== Plumbing

    /// <summary>
    /// Runs a call to Google and turns any failure into a status line, so nothing can escape into WPF. A
    /// refused sign-in goes back to the sign-in screen.
    /// </summary>
    private async Task RunAsync(Func<Task> work)
    {
        _busy++;
        try
        {
            await work();
        }
        catch (OperationCanceledException) when (_closed.IsCancellationRequested)
        {
            // The widget closed mid-call; nothing to show.
        }
        catch (Exception ex)
        {
            StatusText.Text = Describe(ex);
            if (ex is OAuthException { SignInNeeded: true })
            {
                SignInMessage.Text = ex.Message;
                ApplyState();
            }
        }
        finally
        {
            _busy--;
        }
    }

    /// <summary>Like <see cref="RunAsync"/>, for the editor: errors show under the editor, which stays open.</summary>
    private async Task<bool> TryInEditorAsync(Func<Task> work)
    {
        _busy++;
        try
        {
            await work();
            return true;
        }
        catch (OperationCanceledException) when (_closed.IsCancellationRequested)
        {
            return false;
        }
        catch (Exception ex)
        {
            EditorStatus.Text = Describe(ex);
            if (ex is OAuthException { SignInNeeded: true })
            {
                SignInMessage.Text = ex.Message;
                Editing = null;
                ApplyState();
            }

            return false;
        }
        finally
        {
            _busy--;
        }
    }

    /// <summary>Words for a failure. Ours already carry them; network trouble gets a plain sentence.</summary>
    internal static string Describe(Exception ex) => ex switch
    {
        OAuthException or TasksApiException => ex.Message,
        HttpRequestException or IOException => "Couldn't reach Google. Check your internet connection.",
        OperationCanceledException => "Google took too long to answer. Try again.",
        _ => "Something went wrong: " + ex.Message,
    };

    private void OnBackendStateChanged(object? sender, EventArgs e)
    {
        // Another widget's sign-in, or a token refresh on a worker thread, can raise this.
        if (Dispatcher.CheckAccess())
        {
            ApplyState();
        }
        else
        {
            Dispatcher.BeginInvoke(ApplyState);
        }
    }

    /// <summary>Shows the screen that fits the account's state, and loads tasks on arriving at the list.</summary>
    private void ApplyState()
    {
        switch (_backend.State)
        {
            case AccountState.NeedsSetup:
                Show(TasksScreen.Setup);
                break;
            case AccountState.SignedOut:
                Show(TasksScreen.SignIn);
                break;
            case AccountState.SignedIn when Screen is TasksScreen.Setup or TasksScreen.SignIn || Lists.Count == 0:
                Show(TasksScreen.Tasks);
                _ = LoadAsync();
                break;
        }
    }

    private void Show(TasksScreen screen)
    {
        Screen = screen;
        _setupScreen.Visibility = screen == TasksScreen.Setup ? Visibility.Visible : Visibility.Collapsed;
        _signInScreen.Visibility = screen == TasksScreen.SignIn ? Visibility.Visible : Visibility.Collapsed;
        _tasksScreen.Visibility = screen == TasksScreen.Tasks ? Visibility.Visible : Visibility.Collapsed;
        _editorScreen.Visibility = screen == TasksScreen.Editor ? Visibility.Visible : Visibility.Collapsed;
    }

    /// <summary>Redraws the rows from <see cref="_tasks"/>.</summary>
    private void Render()
    {
        Rows = TaskTree.Flatten(_tasks, _prefs.ShowCompleted);
        _rowsPanel.Children.Clear();
        foreach (var row in Rows)
        {
            _rowsPanel.Children.Add(MakeRow(row));
        }

        if (Rows.Count == 0 && CurrentList is not null)
        {
            var empty = Caption(_tasks.Count == 0 ? "No tasks yet. Add one above." : "All done! ✨");
            empty.Margin = new Thickness(0, 16, 0, 0);
            _rowsPanel.Children.Add(empty);
        }

        var open = TaskTree.CountOpen(_tasks);
        AutomationProperties.SetName(this, $"Google Tasks, {CurrentList?.Title}, {open} to do");
    }

    private FrameworkElement MakeRow(TaskRowModel row)
    {
        var task = row.Task;
        var grid = new Grid { Margin = new Thickness(row.Depth * 24, 0, 0, 2) };
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        var title = task.Title.Length == 0 ? "(untitled)" : task.Title;
        var check = new CheckBox { Style = StyleFor(TasksStyles.CheckBoxKey), IsChecked = task.IsCompleted };
        AutomationProperties.SetName(check, (task.IsCompleted ? "Mark not done: " : "Mark done: ") + title);
        check.Click += (_, _) => _ = SetCompletedAsync(task, check.IsChecked == true);
        grid.Children.Add(check);

        var text = new StackPanel();
        var titleText = new TextBlock { Text = title, TextWrapping = TextWrapping.Wrap, FontSize = 13 };
        PluginTheme.Bind(titleText, TextBlock.ForegroundProperty, task.IsCompleted ? PluginTheme.SecondaryText : PluginTheme.Text);
        if (task.IsCompleted)
        {
            titleText.TextDecorations = TextDecorations.Strikethrough;
        }

        text.Children.Add(titleText);

        var details = new List<string>();
        if (DueText.Describe(task.Due, Today()) is { } due)
        {
            details.Add(due);
        }

        if (!string.IsNullOrWhiteSpace(task.Notes))
        {
            details.Add(FirstLine(task.Notes));
        }

        if (details.Count > 0)
        {
            var detail = new TextBlock
            {
                Text = string.Join("  ·  ", details),
                FontSize = 11.5,
                TextTrimming = TextTrimming.CharacterEllipsis,
            };
            var overdue = !task.IsCompleted && DueText.IsOverdue(task.Due, Today());
            PluginTheme.Bind(detail, TextBlock.ForegroundProperty, overdue ? PluginTheme.Accent : PluginTheme.SecondaryText);
            text.Children.Add(detail);
        }

        var open = new Button { Style = StyleFor(TasksStyles.FlatButtonKey), Content = text, HorizontalAlignment = HorizontalAlignment.Stretch };
        AutomationProperties.SetName(open, "Edit: " + title);
        open.Click += (_, _) => BeginEdit(task);
        SetColumn(open, 1);
        grid.Children.Add(open);
        return grid;
    }

    private void OpenListMenu()
    {
        var menu = new ContextMenu { PlacementTarget = ListButton, Placement = PlacementMode.Bottom };
        foreach (var list in Lists)
        {
            var item = new MenuItem { Header = list.Title, IsCheckable = true, IsChecked = list.Id == CurrentList?.Id };
            var id = list.Id;
            item.Click += (_, _) => _ = SelectListAsync(id);
            menu.Items.Add(item);
        }

        if (Lists.Count > 0)
        {
            menu.Items.Add(new Separator());
        }

        var newList = new MenuItem { Header = "New list…" };
        newList.Click += (_, _) => BeginNamingNewList();
        menu.Items.Add(newList);
        menu.IsOpen = true;
    }

    private void OpenMoreMenu(Button anchor)
    {
        var menu = new ContextMenu { PlacementTarget = anchor, Placement = PlacementMode.Bottom };

        var showCompleted = new MenuItem { Header = "Show completed tasks", IsCheckable = true, IsChecked = _prefs.ShowCompleted };
        showCompleted.Click += (_, _) => SetShowCompleted(showCompleted.IsChecked);
        menu.Items.Add(showCompleted);

        var web = new MenuItem { Header = "Open Google Tasks in browser" };
        web.Click += (_, _) => _context.TryOpenUri(new Uri(GoogleTasksWebUrl));
        menu.Items.Add(web);

        menu.Items.Add(new Separator());
        var signOut = new MenuItem { Header = "Sign out" };
        signOut.Click += (_, _) => _ = SignOutAsync();
        menu.Items.Add(signOut);
        menu.IsOpen = true;
    }

    /// <summary>Re-purposes the add box to name a new list; Enter creates it, Escape goes back.</summary>
    private void BeginNamingNewList()
    {
        _namingNewList = true;
        AddBox.Text = "";
        UpdateAddHint();
        AddBox.Focus();
    }

    private void OnAddBoxKeyDown(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape && _namingNewList)
        {
            e.Handled = true;
            _namingNewList = false;
            AddBox.Text = "";
            UpdateAddHint();
            return;
        }

        if (e.Key != Key.Enter || string.IsNullOrWhiteSpace(AddBox.Text))
        {
            return;
        }

        e.Handled = true;
        var text = AddBox.Text;
        AddBox.Text = "";
        if (_namingNewList)
        {
            _namingNewList = false;
            UpdateAddHint();
            _ = CreateListAsync(text);
        }
        else
        {
            _ = AddTaskAsync(text);
        }
    }

    private void UpdateAddHint()
    {
        _addHint.Text = _namingNewList ? "Name the new list, then press Enter" : "Add a task";
        _addHint.Visibility = AddBox.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void ChooseClientFile()
    {
        var dialog = new OpenFileDialog
        {
            Title = "Choose your Google OAuth client file",
            Filter = "OAuth client file (*.json)|*.json|All files (*.*)|*.*",
        };
        if (dialog.ShowDialog() != true)
        {
            return;
        }

        try
        {
            ImportClientJson(File.ReadAllText(dialog.FileName));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            SetupMessage.Text = "Couldn't read that file.";
        }
    }

    private void DisarmDelete()
    {
        _deleteArmed = false;
        DeleteButton.Content = "Delete";
    }

    private void Replace(TaskItem task)
    {
        var index = _tasks.FindIndex(t => t.Id == task.Id);
        if (index >= 0)
        {
            _tasks[index] = task;
        }
    }

    private void SavePrefs(WidgetPrefs prefs)
    {
        _prefs = prefs;
        _storage?.SavePrefs(_context.WidgetId, prefs);
    }

    private static string FirstLine(string text)
    {
        var line = text.Trim().Split('\n')[0].Trim();
        return line.Length > 60 ? line[..60] + "…" : line;
    }

    private Style StyleFor(string key) => (Style)FindResource(key);

    private Button MakeButton(string text, string name)
    {
        var button = new Button { Content = text, Style = StyleFor(TasksStyles.ButtonKey), Margin = new Thickness(0, 0, 6, 0) };
        AutomationProperties.SetName(button, name);
        return button;
    }

    private Button IconButton(string glyph, string name)
    {
        var button = new Button
        {
            Content = glyph,
            Style = StyleFor(TasksStyles.FlatButtonKey),
            FontSize = 15,
            Width = 32,
            Height = 32,
            HorizontalContentAlignment = HorizontalAlignment.Center,
            ToolTip = name,
        };
        AutomationProperties.SetName(button, name);
        return button;
    }

    private static TextBlock Heading(string text)
    {
        var block = new TextBlock
        {
            Text = text,
            FontSize = 16,
            FontWeight = FontWeights.SemiBold,
            TextAlignment = TextAlignment.Center,
            Margin = new Thickness(0, 0, 0, 8),
        };
        PluginTheme.Bind(block, TextBlock.ForegroundProperty, PluginTheme.Text);
        return block;
    }

    private static TextBlock Caption(string text)
    {
        var block = new TextBlock
        {
            Text = text,
            FontSize = 12,
            TextWrapping = TextWrapping.Wrap,
            TextAlignment = TextAlignment.Center,
            Margin = new Thickness(0, 0, 0, 8),
        };
        PluginTheme.Bind(block, TextBlock.ForegroundProperty, PluginTheme.SecondaryText);
        return block;
    }

    private static StackPanel Buttons(params Button[] buttons)
    {
        var panel = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            HorizontalAlignment = HorizontalAlignment.Center,
            Margin = new Thickness(0, 0, 0, 8),
        };
        foreach (var b in buttons)
        {
            panel.Children.Add(b);
        }

        return panel;
    }

    private static StackPanel Centered(params UIElement[] children)
    {
        var panel = new StackPanel { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 8, 0) };
        foreach (var c in children)
        {
            panel.Children.Add(c);
        }

        return panel;
    }
}
