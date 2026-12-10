using System.Net;
using System.Net.Http;
using System.Text.Json;

namespace GlassLedge.Plugins.GoogleTasks;

/// <summary>What Google's token endpoint handed back.</summary>
/// <param name="AccessToken">Sent with every Tasks API call; lasts about an hour.</param>
/// <param name="ExpiresAt">When <paramref name="AccessToken"/> stops working (a minute early, to be safe).</param>
/// <param name="RefreshToken">
/// The long-lived token that gets new access tokens. Only present on the first sign-in, not on refreshes.
/// </param>
internal sealed record TokenResponse(string AccessToken, DateTimeOffset ExpiresAt, string? RefreshToken);

/// <summary>A sign-in or token call Google refused, with a message fit to show the person.</summary>
internal sealed class OAuthException(string message, bool signInNeeded = false) : Exception(message)
{
    /// <summary>
    /// True when the saved sign-in no longer works (revoked, expired, or the client was deleted), so the
    /// widget should go back to its "Sign in" screen instead of retrying.
    /// </summary>
    internal bool SignInNeeded { get; } = signInNeeded;
}

/// <summary>
/// The OAuth 2.0 "installed app" flow Google documents for desktop programs: open the browser at Google's
/// sign-in page, receive the result on a loopback address (<see cref="LoopbackReceiver"/>), and trade the
/// one-time code for tokens. Everything here is plain HTTP; no Google client library is involved.
/// </summary>
internal static class GoogleOAuth
{
    /// <summary>Google's sign-in page.</summary>
    internal const string AuthorizationEndpoint = "https://accounts.google.com/o/oauth2/v2/auth";

    /// <summary>Where codes and refresh tokens are traded for access tokens.</summary>
    internal const string TokenEndpoint = "https://oauth2.googleapis.com/token";

    /// <summary>Where a sign-out tells Google to forget the grant.</summary>
    internal const string RevokeEndpoint = "https://oauth2.googleapis.com/revoke";

    /// <summary>
    /// The only permission the widget asks for: read and write the person's tasks. Nothing else in their
    /// account (mail, calendar, files) is reachable with it.
    /// </summary>
    internal const string TasksScope = "https://www.googleapis.com/auth/tasks";

    /// <summary>
    /// Builds the sign-in address. <c>access_type=offline</c> asks for a refresh token so the widget stays
    /// signed in; <c>prompt=consent</c> makes Google issue a fresh one even if the person signed in before.
    /// </summary>
    internal static Uri BuildAuthorizationUri(string clientId, Uri redirectUri, string codeChallenge, string state)
    {
        var query = string.Join('&', new[]
        {
            ("client_id", clientId),
            ("redirect_uri", redirectUri.AbsoluteUri),
            ("response_type", "code"),
            ("scope", TasksScope),
            ("code_challenge", codeChallenge),
            ("code_challenge_method", "S256"),
            ("state", state),
            ("access_type", "offline"),
            ("prompt", "consent"),
        }.Select(p => $"{p.Item1}={Uri.EscapeDataString(p.Item2)}"));
        return new Uri($"{AuthorizationEndpoint}?{query}");
    }

    /// <summary>
    /// Checks what came back to the loopback address and returns the one-time code.
    /// </summary>
    /// <exception cref="OAuthException">The person cancelled, Google reported an error, or the state didn't match.</exception>
    internal static string CodeFromCallback(IReadOnlyDictionary<string, string> query, string expectedState)
    {
        if (query.TryGetValue("error", out var error))
        {
            throw new OAuthException(error == "access_denied"
                ? "Sign-in was cancelled."
                : $"Google refused the sign-in ({error}).");
        }

        // A mismatched state means this answer isn't for the sign-in this widget started.
        if (!query.TryGetValue("state", out var state) || state != expectedState)
        {
            throw new OAuthException("The sign-in answer didn't match. Try signing in again.");
        }

        if (!query.TryGetValue("code", out var code) || string.IsNullOrEmpty(code))
        {
            throw new OAuthException("Google didn't send a sign-in code. Try signing in again.");
        }

        return code;
    }

    /// <summary>Reads a token endpoint answer.</summary>
    internal static TokenResponse ParseTokenResponse(string json, DateTimeOffset now)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        var accessToken = root.GetProperty("access_token").GetString()
            ?? throw new OAuthException("Google's answer had no access token.");
        var expiresIn = root.TryGetProperty("expires_in", out var e) && e.TryGetInt32(out var seconds) ? seconds : 3600;
        var refresh = root.TryGetProperty("refresh_token", out var r) ? r.GetString() : null;

        // Treat the token as expired a minute early, so a call never starts with one about to lapse.
        return new TokenResponse(accessToken, now.AddSeconds(Math.Max(0, expiresIn - 60)), refresh);
    }

    /// <summary>Trades the one-time code from the browser for tokens.</summary>
    internal static Task<TokenResponse> ExchangeCodeAsync(
        HttpClient http, ClientSecrets client, string code, string codeVerifier, Uri redirectUri, CancellationToken ct) =>
        PostTokenAsync(http, new Dictionary<string, string>
        {
            ["grant_type"] = "authorization_code",
            ["code"] = code,
            ["code_verifier"] = codeVerifier,
            ["redirect_uri"] = redirectUri.AbsoluteUri,
            ["client_id"] = client.ClientId,
            ["client_secret"] = client.ClientSecret,
        }, ct);

    /// <summary>Gets a new access token from the saved refresh token.</summary>
    internal static Task<TokenResponse> RefreshAsync(
        HttpClient http, ClientSecrets client, string refreshToken, CancellationToken ct) =>
        PostTokenAsync(http, new Dictionary<string, string>
        {
            ["grant_type"] = "refresh_token",
            ["refresh_token"] = refreshToken,
            ["client_id"] = client.ClientId,
            ["client_secret"] = client.ClientSecret,
        }, ct);

    /// <summary>
    /// Tells Google to forget the grant. Best effort: a sign-out always forgets the token locally, whether or
    /// not this call gets through.
    /// </summary>
    internal static async Task RevokeAsync(HttpClient http, string token, CancellationToken ct)
    {
        using var content = new FormUrlEncodedContent(new Dictionary<string, string> { ["token"] = token });
        using var response = await http.PostAsync(RevokeEndpoint, content, ct).ConfigureAwait(false);
    }

    private static async Task<TokenResponse> PostTokenAsync(
        HttpClient http, Dictionary<string, string> form, CancellationToken ct)
    {
        using var content = new FormUrlEncodedContent(form);
        using var response = await http.PostAsync(TokenEndpoint, content, ct).ConfigureAwait(false);
        var body = await response.Content.ReadAsStringAsync(ct).ConfigureAwait(false);
        if (response.IsSuccessStatusCode)
        {
            return ParseTokenResponse(body, DateTimeOffset.UtcNow);
        }

        throw ErrorFromTokenResponse(response.StatusCode, body);
    }

    /// <summary>
    /// Turns a failed token call into words. <c>invalid_grant</c> (revoked or expired refresh token) and
    /// <c>invalid_client</c> (the OAuth client was deleted or its secret reset) both mean "sign in again".
    /// </summary>
    internal static OAuthException ErrorFromTokenResponse(HttpStatusCode status, string body)
    {
        string? error = null;
        try
        {
            using var doc = JsonDocument.Parse(body);
            error = doc.RootElement.TryGetProperty("error", out var e) && e.ValueKind == JsonValueKind.String
                ? e.GetString()
                : null;
        }
        catch (JsonException)
        {
            // Not JSON (a proxy's error page, say); fall through to the status code.
        }

        return error switch
        {
            "invalid_grant" => new OAuthException("Your Google sign-in has expired. Sign in again.", signInNeeded: true),
            "invalid_client" or "unauthorized_client" =>
                new OAuthException("Google doesn't recognise the OAuth client. Check the client file, then sign in again.", signInNeeded: true),
            not null => new OAuthException($"Google refused the sign-in ({error})."),
            null => new OAuthException($"Couldn't reach Google's sign-in service ({(int)status})."),
        };
    }
}
