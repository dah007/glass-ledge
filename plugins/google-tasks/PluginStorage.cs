using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;

namespace GlassLedge.Plugins.GoogleTasks;

/// <summary>What one widget remembers: which list it shows and whether completed tasks are visible.</summary>
internal sealed record WidgetPrefs
{
    /// <summary>The list this widget shows, or null for the account's first list.</summary>
    public string? ListId { get; init; }

    /// <summary>Whether completed tasks are drawn (struck through) under the open ones.</summary>
    public bool ShowCompleted { get; init; }
}

/// <summary>The saved sign-in: the person's OAuth client and, once they've signed in, the refresh token.</summary>
internal sealed record SavedAccount
{
    public required string ClientId { get; init; }

    public required string ClientSecret { get; init; }

    public string? RefreshToken { get; init; }
}

/// <summary>
/// The plugin's own files. The plugin API has no storage of its own (deliberately: see
/// docs/plugins/security.md), and plugins are trusted code, so this plugin keeps its data the ordinary way,
/// in a folder of its own beside GlassLedge's settings:
/// <code>
/// %APPDATA%\GlassLedge\plugin-data\google-tasks\
///   account.dat            the client and refresh token, encrypted with DPAPI for this Windows user
///   widgets\&lt;widget id&gt;.json   per-widget choices (<see cref="WidgetPrefs"/>)
/// </code>
/// The account is shared by every Google Tasks widget: sign in once, and each widget can show its own list.
/// Like the app itself, the folder follows <c>GLASSLEDGE_SETTINGS_DIR</c> when that is set (test isolation).
/// </summary>
internal sealed class PluginStorage(string directory)
{
    // Extra input to DPAPI, so another program running as the same user can't decrypt account.dat by
    // simply calling Unprotect on it without knowing this value. A speed bump, not a lock: see security.md.
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("GlassLedge.GoogleTasks.v1");

    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    /// <summary>The folder this store reads and writes.</summary>
    internal string Directory { get; } = directory;

    /// <summary>The default location, as described on the class.</summary>
    internal static PluginStorage ForCurrentUser()
    {
        var root = Environment.GetEnvironmentVariable("GLASSLEDGE_SETTINGS_DIR");
        if (string.IsNullOrWhiteSpace(root))
        {
            root = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "GlassLedge");
        }

        return new PluginStorage(Path.Combine(root, "plugin-data", "google-tasks"));
    }

    private string AccountPath => Path.Combine(Directory, "account.dat");

    /// <summary>The saved account, or null when there is none or it can't be read (for example, copied from another PC).</summary>
    internal SavedAccount? LoadAccount()
    {
        try
        {
            if (!File.Exists(AccountPath))
            {
                return null;
            }

            var plain = ProtectedData.Unprotect(File.ReadAllBytes(AccountPath), Entropy, DataProtectionScope.CurrentUser);
            return JsonSerializer.Deserialize<SavedAccount>(plain);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException or JsonException)
        {
            return null;
        }
    }

    /// <summary>Saves the account, encrypted. Written to a temporary file first, so a crash never leaves half a file.</summary>
    internal void SaveAccount(SavedAccount account)
    {
        var plain = JsonSerializer.SerializeToUtf8Bytes(account);
        WriteAtomically(AccountPath, ProtectedData.Protect(plain, Entropy, DataProtectionScope.CurrentUser));
    }

    /// <summary>Forgets the account entirely (client and token).</summary>
    internal void DeleteAccount()
    {
        if (File.Exists(AccountPath))
        {
            File.Delete(AccountPath);
        }
    }

    /// <summary>One widget's choices, or the defaults when it has none saved yet.</summary>
    internal WidgetPrefs LoadPrefs(Guid widgetId)
    {
        try
        {
            var path = PrefsPath(widgetId);
            return File.Exists(path)
                ? JsonSerializer.Deserialize<WidgetPrefs>(File.ReadAllBytes(path)) ?? new WidgetPrefs()
                : new WidgetPrefs();
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException)
        {
            return new WidgetPrefs();
        }
    }

    /// <summary>Saves one widget's choices. Failure is swallowed: losing a list choice isn't worth an error.</summary>
    internal void SavePrefs(Guid widgetId, WidgetPrefs prefs)
    {
        try
        {
            WriteAtomically(PrefsPath(widgetId), JsonSerializer.SerializeToUtf8Bytes(prefs, Json));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // Nothing to do; the widget works on with the choice in memory.
        }
    }

    private string PrefsPath(Guid widgetId) => Path.Combine(Directory, "widgets", widgetId.ToString("D") + ".json");

    private static void WriteAtomically(string path, byte[] bytes)
    {
        System.IO.Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temp = path + ".tmp";
        File.WriteAllBytes(temp, bytes);
        File.Move(temp, path, overwrite: true);
    }
}
