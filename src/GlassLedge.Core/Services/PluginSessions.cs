using System.Collections.Concurrent;
using System.Security.Cryptography;
using System.Text;

namespace GlassLedge.Core.Services;

/// <summary>
/// Who is calling the plugin API: one running plugin widget. Every request carries the widget's token, and the
/// token decides the caller, so a plugin can only ever change its own widget.
/// </summary>
/// <param name="PluginId">The <c>id</c> from the plugin's plugin.json.</param>
/// <param name="WidgetId">The widget this copy of the plugin's program draws.</param>
public sealed record PluginCaller(string PluginId, Guid WidgetId);

/// <summary>
/// The tokens of the plugin programs GlassLedge has started. GlassLedge makes a new random token each time
/// it starts a plugin's program, hands it over in an environment variable, and forgets it when the program
/// stops. Safe to use from any thread: the API server checks tokens off the UI thread.
/// </summary>
public sealed class PluginSessions
{
    /// <summary>The prefix every token starts with, so one is easy to recognize in a log or a bug report.</summary>
    public const string TokenPrefix = "glp_";

    private readonly ConcurrentDictionary<string, PluginCaller> _byToken = new(StringComparer.Ordinal);

    /// <summary>How many plugin programs currently hold a token.</summary>
    public int Count => _byToken.Count;

    /// <summary>Makes and remembers a new token for one widget's program.</summary>
    public string Issue(PluginCaller caller)
    {
        ArgumentNullException.ThrowIfNull(caller);

        // 32 random bytes: far beyond guessing, even by a program on the same PC trying ports and tokens.
        var token = TokenPrefix + Convert.ToHexString(RandomNumberGenerator.GetBytes(32)).ToLowerInvariant();
        _byToken[token] = caller;
        return token;
    }

    /// <summary>Forgets a token, so a stopped program (or anyone who copied its token) is refused from now on.</summary>
    public void Revoke(string token)
    {
        if (!string.IsNullOrEmpty(token))
        {
            _byToken.TryRemove(token, out _);
        }
    }

    /// <summary>Forgets every token held for one widget.</summary>
    public void RevokeWidget(Guid widgetId)
    {
        foreach (var (token, caller) in _byToken)
        {
            if (caller.WidgetId == widgetId)
            {
                _byToken.TryRemove(token, out _);
            }
        }
    }

    /// <summary>
    /// Finds the caller for a token, or null when the token is unknown. Compared in constant time, so how long
    /// a refusal takes says nothing about how close a guess was.
    /// </summary>
    public PluginCaller? Find(string? token)
    {
        if (string.IsNullOrEmpty(token) || !token.StartsWith(TokenPrefix, StringComparison.Ordinal))
        {
            return null;
        }

        var offered = Encoding.UTF8.GetBytes(token);
        PluginCaller? found = null;
        foreach (var (known, caller) in _byToken)
        {
            if (CryptographicOperations.FixedTimeEquals(offered, Encoding.UTF8.GetBytes(known)))
            {
                found = caller;
            }
        }

        return found;
    }

    /// <summary>
    /// Reads the token from an HTTP <c>Authorization</c> header value (<c>Bearer &lt;token&gt;</c>), or null when the
    /// header is missing or isn't a bearer token.
    /// </summary>
    public static string? TokenFromAuthorizationHeader(string? header)
    {
        const string scheme = "Bearer ";
        return header is not null && header.StartsWith(scheme, StringComparison.OrdinalIgnoreCase)
            ? header[scheme.Length..].Trim()
            : null;
    }
}
