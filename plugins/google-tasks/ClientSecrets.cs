using System.Text.Json;

namespace GlassLedge.Plugins.GoogleTasks;

/// <summary>
/// The person's own Google OAuth client: the id and secret from the JSON file Google Cloud Console offers
/// for download when you create a "Desktop app" OAuth client (see README.md).
/// <para>
/// Google documents a desktop client's secret as not really secret (anyone with the app could read it),
/// and protects the sign-in with PKCE instead. It is still stored encrypted, beside the refresh token.
/// </para>
/// </summary>
internal sealed record ClientSecrets(string ClientId, string ClientSecret)
{
    /// <summary>
    /// Reads the downloaded file. It looks like <c>{"installed": {"client_id": "...", "client_secret": "..."}}</c>.
    /// A "web" client file is refused with a message saying why, since its redirect rules don't allow the
    /// loopback address this widget signs in through.
    /// </summary>
    /// <returns>The client, or null with <paramref name="error"/> saying what's wrong in words the person can act on.</returns>
    internal static ClientSecrets? TryParse(string json, out string? error)
    {
        error = null;
        try
        {
            using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { AllowTrailingCommas = true });
            var root = doc.RootElement;
            if (root.ValueKind != JsonValueKind.Object)
            {
                error = "That file isn't a Google OAuth client file.";
                return null;
            }

            if (!root.TryGetProperty("installed", out var installed))
            {
                error = root.TryGetProperty("web", out _)
                    ? "That's a \"Web application\" client. Create a \"Desktop app\" OAuth client instead (see the setup guide)."
                    : "That file isn't a Google OAuth client file.";
                return null;
            }

            var id = installed.TryGetProperty("client_id", out var idElement) ? idElement.GetString() : null;
            var secret = installed.TryGetProperty("client_secret", out var secretElement) ? secretElement.GetString() : null;
            if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(secret))
            {
                error = "That client file is missing its client id or secret.";
                return null;
            }

            return new ClientSecrets(id.Trim(), secret.Trim());
        }
        catch (JsonException)
        {
            error = "That file isn't a Google OAuth client file.";
            return null;
        }
    }
}
