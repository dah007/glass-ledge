using System.IO;
using GlassLedge.Plugins.GoogleTasks;

namespace GlassLedge.Plugins.Tests.GoogleTasks;

public sealed class PluginStorageTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "glassledge-tasks-" + Guid.NewGuid().ToString("N"));

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, recursive: true);
        }
    }

    [Fact]
    public void Account_RoundTripsAndIsNotStoredInPlainText()
    {
        var storage = new PluginStorage(_dir);
        var account = new SavedAccount { ClientId = "id", ClientSecret = "secret", RefreshToken = "refresh-token-value" };

        storage.SaveAccount(account);

        Assert.Equal(account, new PluginStorage(_dir).LoadAccount());
        var raw = File.ReadAllText(Path.Combine(_dir, "account.dat"));
        Assert.DoesNotContain("refresh-token-value", raw);
    }

    [Fact]
    public void LoadAccount_IsNullWhenMissingOrUnreadable()
    {
        var storage = new PluginStorage(_dir);
        Assert.Null(storage.LoadAccount());

        Directory.CreateDirectory(_dir);
        File.WriteAllText(Path.Combine(_dir, "account.dat"), "garbage");
        Assert.Null(storage.LoadAccount());
    }

    [Fact]
    public void DeleteAccount_ForgetsIt()
    {
        var storage = new PluginStorage(_dir);
        storage.SaveAccount(new SavedAccount { ClientId = "id", ClientSecret = "s" });

        storage.DeleteAccount();

        Assert.Null(storage.LoadAccount());
    }

    [Fact]
    public void Prefs_AreKeptPerWidget()
    {
        var storage = new PluginStorage(_dir);
        var a = Guid.NewGuid();
        var b = Guid.NewGuid();

        storage.SavePrefs(a, new WidgetPrefs { ListId = "work", ShowCompleted = true });

        Assert.Equal(new WidgetPrefs { ListId = "work", ShowCompleted = true }, storage.LoadPrefs(a));
        Assert.Equal(new WidgetPrefs(), storage.LoadPrefs(b));
    }
}
