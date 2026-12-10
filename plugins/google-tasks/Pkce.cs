using System.Security.Cryptography;
using System.Text;

namespace GlassLedge.Plugins.GoogleTasks;

/// <summary>
/// Proof Key for Code Exchange (RFC 7636): a one-time secret that ties the browser sign-in to this widget,
/// so a code intercepted on the way back to the loopback address is useless to anyone else.
/// </summary>
internal static class Pkce
{
    /// <summary>A fresh 43-character code verifier (32 random bytes, base64url).</summary>
    internal static string CreateVerifier() => Base64Url(RandomNumberGenerator.GetBytes(32));

    /// <summary>The S256 challenge sent in the sign-in address: base64url(SHA-256(verifier)).</summary>
    internal static string ChallengeFor(string verifier) =>
        Base64Url(SHA256.HashData(Encoding.ASCII.GetBytes(verifier)));

    /// <summary>A random value for the OAuth <c>state</c> parameter.</summary>
    internal static string CreateState() => Base64Url(RandomNumberGenerator.GetBytes(16));

    private static string Base64Url(byte[] bytes) =>
        Convert.ToBase64String(bytes).TrimEnd('=').Replace('+', '-').Replace('/', '_');
}
