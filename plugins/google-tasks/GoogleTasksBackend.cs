using System.Net.Http;

namespace GlassLedge.Plugins.GoogleTasks;

/// <summary>
/// The real <see cref="ITasksBackend"/>: the saved account (<see cref="PluginStorage"/>), the sign-in
/// (<see cref="GoogleOAuth"/>) and the API calls (<see cref="GoogleTasksClient"/>), put together.
/// <para>
/// One instance serves every Google Tasks widget, so signing in on one signs in all of them. All of its
/// members are called on the UI thread; the only shared state touched off it is the access token, which
/// <see cref="_tokenLock"/> guards.
/// </para>
/// </summary>
internal sealed class GoogleTasksBackend : ITasksBackend
{
    /// <summary>How long the browser sign-in may take before the widget gives up waiting.</summary>
    internal static readonly TimeSpan SignInTimeout = TimeSpan.FromMinutes(5);

    private readonly PluginStorage _storage;
    private readonly HttpClient _http;
    private readonly GoogleTasksClient _client;
    private readonly SemaphoreSlim _tokenLock = new(1, 1);
    private SavedAccount? _account;
    private TokenResponse? _token;
    private CancellationTokenSource? _signIn;

    internal GoogleTasksBackend(PluginStorage storage, HttpClient http)
    {
        _storage = storage;
        _http = http;
        _account = storage.LoadAccount();
        _client = new GoogleTasksClient(http, GetAccessTokenAsync);
    }

    public AccountState State => _account switch
    {
        null => AccountState.NeedsSetup,
        { RefreshToken: null } => AccountState.SignedOut,
        _ => AccountState.SignedIn,
    };

    public event EventHandler? StateChanged;

    public bool ImportClient(string clientJson, out string? error)
    {
        if (ClientSecrets.TryParse(clientJson, out error) is not { } client)
        {
            return false;
        }

        // A new client means any old refresh token (issued to the old client) is useless: start signed out.
        Save(new SavedAccount { ClientId = client.ClientId, ClientSecret = client.ClientSecret });
        return true;
    }

    public void ForgetClient()
    {
        _signIn?.Cancel();
        _storage.DeleteAccount();
        _account = null;
        _token = null;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }

    public async Task SignInAsync(Func<Uri, bool> openBrowser, CancellationToken ct)
    {
        var account = _account ?? throw new InvalidOperationException("Set up the OAuth client first.");
        var client = new ClientSecrets(account.ClientId, account.ClientSecret);

        // Only one sign-in at a time: starting another (from this or another widget) abandons the first.
        _signIn?.Cancel();
        using var signIn = CancellationTokenSource.CreateLinkedTokenSource(ct);
        signIn.CancelAfter(SignInTimeout);
        _signIn = signIn;
        try
        {
            using var receiver = new LoopbackReceiver();
            var verifier = Pkce.CreateVerifier();
            var state = Pkce.CreateState();
            var uri = GoogleOAuth.BuildAuthorizationUri(client.ClientId, receiver.RedirectUri, Pkce.ChallengeFor(verifier), state);
            if (!openBrowser(uri))
            {
                throw new OAuthException("Couldn't open your web browser to sign in.");
            }

            var query = await receiver.WaitForCallbackAsync(signIn.Token);
            var code = GoogleOAuth.CodeFromCallback(query, state);
            var token = await GoogleOAuth.ExchangeCodeAsync(_http, client, code, verifier, receiver.RedirectUri, signIn.Token);
            if (token.RefreshToken is null)
            {
                throw new OAuthException("Google didn't grant lasting access. Try signing in again.");
            }

            _token = token;
            Save(account with { RefreshToken = token.RefreshToken });
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested && signIn.IsCancellationRequested && _signIn == signIn)
        {
            throw new OAuthException("Sign-in timed out. Try again when you're ready.");
        }
        finally
        {
            if (_signIn == signIn)
            {
                _signIn = null;
            }
        }
    }

    public async Task SignOutAsync()
    {
        if (_account?.RefreshToken is not { } refresh)
        {
            return;
        }

        Save(_account with { RefreshToken = null });
        _token = null;
        try
        {
            using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            await GoogleOAuth.RevokeAsync(_http, refresh, timeout.Token);
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException)
        {
            // Signed out locally regardless; the person can also remove access at myaccount.google.com.
        }
    }

    public Task<IReadOnlyList<TaskListInfo>> GetListsAsync(CancellationToken ct) => _client.GetListsAsync(ct);

    public Task<IReadOnlyList<TaskItem>> GetTasksAsync(string listId, CancellationToken ct) => _client.GetTasksAsync(listId, ct);

    public Task<TaskItem> AddTaskAsync(string listId, string title, string? parentId, CancellationToken ct) =>
        _client.AddTaskAsync(listId, title, parentId, ct);

    public Task<TaskItem> UpdateTaskAsync(string listId, TaskItem task, CancellationToken ct) =>
        _client.UpdateTaskAsync(listId, task, ct);

    public Task DeleteTaskAsync(string listId, string taskId, CancellationToken ct) =>
        _client.DeleteTaskAsync(listId, taskId, ct);

    public Task<TaskListInfo> CreateListAsync(string title, CancellationToken ct) => _client.CreateListAsync(title, ct);

    /// <summary>
    /// Hands <see cref="GoogleTasksClient"/> a current access token, refreshing it when it has lapsed or
    /// when the client asks (after a 401). A refresh Google refuses for good (revoked access) signs out.
    /// </summary>
    private async Task<string> GetAccessTokenAsync(bool forceRefresh, CancellationToken ct)
    {
        await _tokenLock.WaitAsync(ct).ConfigureAwait(false);
        try
        {
            if (!forceRefresh && _token is { } current && current.ExpiresAt > DateTimeOffset.UtcNow)
            {
                return current.AccessToken;
            }

            var account = _account;
            if (account?.RefreshToken is not { } refresh)
            {
                throw new OAuthException("Sign in to Google to see your tasks.", signInNeeded: true);
            }

            try
            {
                _token = await GoogleOAuth.RefreshAsync(
                    _http, new ClientSecrets(account.ClientId, account.ClientSecret), refresh, ct).ConfigureAwait(false);
                return _token.AccessToken;
            }
            catch (OAuthException ex) when (ex.SignInNeeded)
            {
                _token = null;
                _account = account with { RefreshToken = null };
                _storage.SaveAccount(_account);

                // May be off the UI thread here (ConfigureAwait(false) above); TasksView marshals it back.
                StateChanged?.Invoke(this, EventArgs.Empty);
                throw;
            }
        }
        finally
        {
            _tokenLock.Release();
        }
    }

    private void Save(SavedAccount account)
    {
        _storage.SaveAccount(account);
        _account = account;
        StateChanged?.Invoke(this, EventArgs.Empty);
    }
}
