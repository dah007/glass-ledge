using System.IO;
using System.Net.Http;
using GlassLedge.Plugins.GoogleTasks;

namespace GlassLedge.Plugins.Tests.GoogleTasks;

public sealed class TasksViewTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "glassledge-tasks-view-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    private static TaskItem T(string id, string title, string position = "1", bool done = false, string? parent = null) =>
        new(id, title, null, done, null, parent, position);

    [Fact]
    public void WithoutAClient_ShowsSetup_AndAGoodFileMovesOnToSignIn()
    {
        Sta.Run(() =>
        {
            var backend = new FakeTasksBackend { State = AccountState.NeedsSetup };
            var view = new TasksView(new FakeWidgetContext(), backend, null);
            Assert.Equal(TasksScreen.Setup, view.Screen);

            Assert.False(view.ImportClientJson("""{"web":{}}"""));
            Assert.Contains("Desktop app", view.SetupMessage.Text);

            Assert.True(view.ImportClientJson("""{"installed":{"client_id":"a","client_secret":"b"}}"""));
            Assert.Equal(TasksScreen.SignIn, view.Screen);
        });
    }

    [Fact]
    public void SigningIn_OpensTheBrowserThroughGlassLedge_ThenShowsTheTasks()
    {
        Sta.Run(() =>
        {
            var backend = new FakeTasksBackend { State = AccountState.SignedOut };
            backend.Tasks["L1"].Add(T("a", "Buy milk"));
            var context = new FakeWidgetContext();
            var view = new TasksView(context, backend, null);

            view.SignInAsync().GetAwaiter().GetResult();

            Assert.Equal("accounts.google.com", Assert.Single(context.Opened).Host);
            Assert.Equal(TasksScreen.Tasks, view.Screen);
            Assert.Equal("Buy milk", Assert.Single(view.Rows).Task.Title);
        });
    }

    [Fact]
    public void AFailedSignIn_StaysOnTheSignInScreenWithTheReason()
    {
        Sta.Run(() =>
        {
            var backend = new FakeTasksBackend { State = AccountState.SignedOut, SignInFailure = new OAuthException("Sign-in was cancelled.") };
            var view = new TasksView(new FakeWidgetContext(), backend, null);

            view.SignInAsync().GetAwaiter().GetResult();

            Assert.Equal(TasksScreen.SignIn, view.Screen);
            Assert.Equal("Sign-in was cancelled.", view.SignInMessage.Text);
            Assert.True(view.SignInButton.IsEnabled);
        });
    }

    [Fact]
    public void SignedIn_LoadsTheFirstListAndHidesCompletedTasks()
    {
        Sta.Run(() =>
        {
            var backend = new FakeTasksBackend();
            backend.Tasks["L1"].AddRange([T("a", "Open", "1"), T("b", "Done", "2", done: true)]);

            var view = new TasksView(new FakeWidgetContext(), backend, null);

            Assert.Equal("L1", view.CurrentList?.Id);
            Assert.Equal(["Open"], view.Rows.Select(r => r.Task.Title));

            view.SetShowCompleted(true);
            Assert.Equal(["Open", "Done"], view.Rows.Select(r => r.Task.Title));
        });
    }

    [Fact]
    public void AddTask_AddsToTheCurrentList()
    {
        Sta.Run(() =>
        {
            var backend = new FakeTasksBackend();
            var view = new TasksView(new FakeWidgetContext(), backend, null);

            view.AddTaskAsync("  Call mum  ").GetAwaiter().GetResult();
            view.AddTaskAsync("   ").GetAwaiter().GetResult();

            Assert.Equal("Call mum", Assert.Single(backend.Tasks["L1"]).Title);
            Assert.Equal("Call mum", Assert.Single(view.Rows).Task.Title);
        });
    }

    [Fact]
    public void CheckingOff_SavesAndHidesTheTask()
    {
        Sta.Run(() =>
        {
            var backend = new FakeTasksBackend();
            backend.Tasks["L1"].Add(T("a", "Buy milk"));
            var view = new TasksView(new FakeWidgetContext(), backend, null);

            view.SetCompletedAsync(view.Rows[0].Task, true).GetAwaiter().GetResult();

            Assert.True(backend.Tasks["L1"][0].IsCompleted);
            Assert.Empty(view.Rows);
        });
    }

    [Fact]
    public void ACheckOffGoogleRefuses_PutsTheTaskBackAndSaysWhy()
    {
        Sta.Run(() =>
        {
            var backend = new FakeTasksBackend();
            backend.Tasks["L1"].Add(T("a", "Buy milk"));
            var view = new TasksView(new FakeWidgetContext(), backend, null);
            backend.FailNext = new HttpRequestException("offline");

            view.SetCompletedAsync(view.Rows[0].Task, true).GetAwaiter().GetResult();

            Assert.False(Assert.Single(view.Rows).Task.IsCompleted);
            Assert.Contains("internet connection", view.StatusText.Text);
        });
    }

    [Fact]
    public void Editing_SavesTitleNotesAndDueDate()
    {
        Sta.Run(() =>
        {
            var backend = new FakeTasksBackend();
            backend.Tasks["L1"].Add(T("a", "Buy milk"));
            var view = new TasksView(new FakeWidgetContext(), backend, null);

            view.BeginEdit(view.Rows[0].Task);
            Assert.Equal(TasksScreen.Editor, view.Screen);
            view.EditTitle.Text = "Buy oat milk";
            view.EditNotes.Text = "  the barista one ";
            view.EditDue.SelectedDate = new DateTime(2026, 12, 24);
            view.SaveEditAsync().GetAwaiter().GetResult();

            Assert.Equal(TasksScreen.Tasks, view.Screen);
            var saved = backend.Tasks["L1"][0];
            Assert.Equal("Buy oat milk", saved.Title);
            Assert.Equal("the barista one", saved.Notes);
            Assert.Equal(new DateOnly(2026, 12, 24), saved.Due);
        });
    }

    [Fact]
    public void Delete_NeedsASecondPress()
    {
        Sta.Run(() =>
        {
            var backend = new FakeTasksBackend();
            backend.Tasks["L1"].AddRange([T("a", "Parent"), T("a1", "Child", parent: "a")]);
            var view = new TasksView(new FakeWidgetContext(), backend, null);
            view.BeginEdit(view.Rows[0].Task);

            view.DeleteEditingAsync().GetAwaiter().GetResult();
            Assert.Equal(2, backend.Tasks["L1"].Count);
            Assert.Equal("Really delete?", view.DeleteButton.Content);

            view.DeleteEditingAsync().GetAwaiter().GetResult();
            Assert.Empty(backend.Tasks["L1"]);
            Assert.Empty(view.Rows);
            Assert.Equal(TasksScreen.Tasks, view.Screen);
        });
    }

    [Fact]
    public void AddSubtask_FromTheEditorIndentsUnderTheParent()
    {
        Sta.Run(() =>
        {
            var backend = new FakeTasksBackend();
            backend.Tasks["L1"].Add(T("a", "Trip"));
            var view = new TasksView(new FakeWidgetContext(), backend, null);
            view.BeginEdit(view.Rows[0].Task);

            view.SubtaskBox.Text = "Pack";
            view.AddSubtaskAsync().GetAwaiter().GetResult();

            Assert.Equal(TasksScreen.Editor, view.Screen);
            Assert.Equal([("Trip", 0), ("Pack", 1)], view.Rows.Select(r => (r.Task.Title, r.Depth)));
        });
    }

    [Fact]
    public void ChoosingAList_IsRememberedForThatWidget()
    {
        Sta.Run(() =>
        {
            var backend = new FakeTasksBackend();
            backend.Tasks["L2"].Add(T("w", "Report"));
            var storage = new PluginStorage(_dir);
            var context = new FakeWidgetContext();

            new TasksView(context, backend, storage).SelectListAsync("L2").GetAwaiter().GetResult();
            var reopened = new TasksView(context, backend, storage);
            var other = new TasksView(new FakeWidgetContext(), backend, storage);

            Assert.Equal("L2", reopened.CurrentList?.Id);
            Assert.Equal("Report", Assert.Single(reopened.Rows).Task.Title);
            Assert.Equal("L1", other.CurrentList?.Id);
        });
    }

    [Fact]
    public void CreateList_SwitchesToTheNewList()
    {
        Sta.Run(() =>
        {
            var backend = new FakeTasksBackend();
            var view = new TasksView(new FakeWidgetContext(), backend, null);

            view.CreateListAsync(" Groceries ").GetAwaiter().GetResult();

            Assert.Equal("Groceries", view.CurrentList?.Title);
            Assert.Equal(3, view.Lists.Count);
        });
    }

    [Fact]
    public void SigningOutAnywhere_SendsEveryWidgetBackToSignIn()
    {
        Sta.Run(() =>
        {
            var backend = new FakeTasksBackend();
            var a = new TasksView(new FakeWidgetContext(), backend, null);
            var b = new TasksView(new FakeWidgetContext(), backend, null);

            a.SignOutAsync().GetAwaiter().GetResult();

            Assert.Equal(TasksScreen.SignIn, a.Screen);
            Assert.Equal(TasksScreen.SignIn, b.Screen);
        });
    }

    [Fact]
    public void AnExpiredSignIn_GoesBackToTheSignInScreen()
    {
        Sta.Run(() =>
        {
            var backend = new FakeTasksBackend();
            var view = new TasksView(new FakeWidgetContext(), backend, null);
            backend.State = AccountState.SignedOut;
            backend.FailNext = new OAuthException("Your Google sign-in has expired. Sign in again.", signInNeeded: true);

            view.LoadAsync().GetAwaiter().GetResult();

            Assert.Equal(TasksScreen.SignIn, view.Screen);
            Assert.Contains("expired", view.SignInMessage.Text);
        });
    }

    [Fact]
    public void ClosingTheWidget_StopsListeningToTheAccount()
    {
        Sta.Run(() =>
        {
            var backend = new FakeTasksBackend();
            var context = new FakeWidgetContext();
            var view = new TasksView(context, backend, null);

            context.RaiseClosed();
            backend.SetState(AccountState.SignedOut);

            Assert.Equal(TasksScreen.Tasks, view.Screen);
        });
    }

    [Fact]
    public void ThePlugin_BuildsATasksView()
    {
        Sta.Run(() =>
        {
            var dir = Path.Combine(_dir, "settings");
            var previous = Environment.GetEnvironmentVariable("GLASSLEDGE_SETTINGS_DIR");
            Environment.SetEnvironmentVariable("GLASSLEDGE_SETTINGS_DIR", dir);
            try
            {
                var body = new GoogleTasksPlugin().CreateBody(new FakeWidgetContext());

                var view = Assert.IsType<TasksView>(body);
                Assert.Equal(TasksScreen.Setup, view.Screen);
            }
            finally
            {
                Environment.SetEnvironmentVariable("GLASSLEDGE_SETTINGS_DIR", previous);
            }
        });
    }
}
