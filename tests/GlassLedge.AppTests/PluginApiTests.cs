using System.Net;
using System.Net.Http;
using System.Text;
using System.Text.Json;
using GlassLedge.App.Api;
using GlassLedge.Core.Services;
using GlassLedge.PluginSdk;
using ApiWidgetEvent = GlassLedge.App.Api.WidgetEvent;
using ApiWidgetEventKind = GlassLedge.App.Api.WidgetEventKind;
using SdkMenuItemInput = GlassLedge.PluginSdk.MenuItemInput;
using SdkWidgetInfo = GlassLedge.PluginSdk.WidgetInfo;

namespace GlassLedge.AppTests;

/// <summary>
/// The plugin API end to end: the real server (Kestrel on 127.0.0.1, the real schema and guard) with a fake app
/// behind it, called with the real SDK client. This is what a plugin program does, minus the window.
/// </summary>
public sealed class PluginApiTests : IAsyncLifetime
{
    private readonly FakePluginApiHost _host = new();
    private readonly PluginSessions _sessions = new();
    private readonly Guid _clock = Guid.NewGuid();
    private readonly Guid _otherClock = Guid.NewGuid();
    private PluginApiServer _server = null!;

    public async Task InitializeAsync()
    {
        _host.Positions[_clock] = new PositionInfo(100, 200);
        _host.Positions[_otherClock] = new PositionInfo(900, 50);
        _server = await PluginApiServer.StartAsync(_host, _sessions);
    }

    public async Task DisposeAsync() => await _server.DisposeAsync();

    private GlassLedgeClient ClientFor(Guid widgetId) =>
        new(_server.Endpoint, _sessions.Issue(new PluginCaller("clock", widgetId)), widgetId, "clock");

    [Fact]
    public void ApiVersion_MatchesTheSdkAndTheManifestReader()
    {
        Assert.Equal(PluginApiInfo.Version, PluginManifestReader.SupportedApiVersion);
    }

    [Fact]
    public void TheServer_ListensOnLoopbackOnly()
    {
        Assert.Equal("127.0.0.1", _server.Endpoint.Host);
        Assert.Equal("/graphql", _server.Endpoint.AbsolutePath);
    }

    // ---- The four base operations ----

    [Fact]
    public async Task Menu_ReturnsGlassLedgesDefaultMenu()
    {
        using var client = ClientFor(_clock);

        var menu = await client.ExecuteAsync<IReadOnlyList<MenuItem>>(
            "{ menu { id label enabled checked isSeparator source children { id checked } } }", "menu");

        Assert.Equal(["color", "size", "separator", "remove"], menu.Select(item => item.Id));
        Assert.All(menu, item => Assert.Equal(GlassLedge.PluginSdk.MenuItemSource.Default, item.Source));
        Assert.True(menu[1].Children![1].Checked);
        Assert.True(menu[2].IsSeparator);
    }

    [Fact]
    public async Task Sizes_ReturnsAllFourTiers_WithThePluginsOwnOverridingTheDefault()
    {
        using var client = ClientFor(_clock);

        var sizes = await client.ExecuteAsync<WidgetSizes>(
            "{ sizes { resizable current currentSize { width height } tiers { tier width height isCurrent } } }", "sizes");

        Assert.True(sizes.Resizable);
        Assert.Equal(GlassLedge.PluginSdk.WidgetSize.Medium, sizes.Current);
        Assert.Equal(4, sizes.Tiers.Count);
        Assert.Equal(600, sizes.Tiers.Single(t => t.Tier == GlassLedge.PluginSdk.WidgetSize.Medium).Width);
        Assert.Equal(PluginSizes.DefaultTiers[Core.Models.WidgetSize.Small].Width, sizes.Tiers.Single(t => t.Tier == GlassLedge.PluginSdk.WidgetSize.Small).Width);
    }

    [Fact]
    public async Task Position_WithoutAnId_IsTheCallersOwnWidget()
    {
        using var client = ClientFor(_clock);

        var position = await client.ExecuteAsync<WidgetPosition>("{ position { x y } }", "position");

        Assert.Equal(new WidgetPosition(100, 200), position);
    }

    [Fact]
    public async Task Position_WithAnId_ReadsAnotherWidget()
    {
        using var client = ClientFor(_clock);

        var position = await client.ExecuteAsync<WidgetPosition>(
            "query ($id: UUID!) { position(widgetId: $id) { x y } }", "position", new { id = _otherClock });

        Assert.Equal(new WidgetPosition(900, 50), position);
    }

    [Fact]
    public async Task Position_ForAnUnknownWidget_IsAPlainError()
    {
        using var client = ClientFor(_clock);

        var error = await Assert.ThrowsAsync<GlassLedgeApiException>(() => client.ExecuteAsync(
            "query ($id: UUID!) { position(widgetId: $id) { x y } }", new { id = Guid.NewGuid() }));

        Assert.Contains("no widget with the id", error.Message);
    }

    [Fact]
    public async Task MergeMenu_PutsThePluginsItemsBeforeTheDefaults_AndRemembersThem()
    {
        using var client = ClientFor(_clock);
        IReadOnlyList<SdkMenuItemInput> items = [new("refresh", "Refresh now"), new("units", "Units") { Children = [new("units.c", "Celsius") { Checked = true }] }];

        var merged = await client.ExecuteAsync<IReadOnlyList<MenuItem>>(
            "mutation ($items: [MenuItemInput!]!, $includeDefault: Boolean!) { mergeMenu(items: $items, includeDefault: $includeDefault) { id source isSeparator children { id checked source } } }",
            "mergeMenu",
            new { items, includeDefault = true });

        Assert.Equal(["refresh", "units", "separator", "color", "size", "separator", "remove"], merged.Select(item => item.Id));
        Assert.Equal(GlassLedge.PluginSdk.MenuItemSource.Plugin, merged[0].Source);
        Assert.Equal(GlassLedge.PluginSdk.MenuItemSource.Plugin, merged[1].Children![0].Source);
        Assert.True(_host.Menus[_clock].IncludeDefault);
    }

    [Fact]
    public async Task MergeMenu_WithoutDefaults_IsOnlyThePluginsItems()
    {
        using var client = ClientFor(_clock);

        var merged = await client.ExecuteAsync<IReadOnlyList<MenuItem>>(
            "mutation { mergeMenu(items: [{ id: \"refresh\", label: \"Refresh now\" }], includeDefault: false) { id } }", "mergeMenu");

        Assert.Equal(["refresh"], merged.Select(item => item.Id));
    }

    [Fact]
    public async Task MergeMenu_RefusingAnItem_ExplainsWhy()
    {
        using var client = ClientFor(_clock);

        var error = await Assert.ThrowsAsync<GlassLedgeApiException>(() => client.ExecuteAsync(
            "mutation { mergeMenu(items: [{ id: \"color\", label: \"Mine\" }], includeDefault: true) { id } }"));

        Assert.Contains("\"color\" is one of GlassLedge's own menu ids", error.Message);
    }

    // ---- The rest of the surface ----

    [Fact]
    public async Task Me_DescribesTheCallingWidget_AndTwoTokensSeeTwoWidgets()
    {
        using var mine = ClientFor(_clock);
        using var theirs = ClientFor(_otherClock);
        const string query = "{ me { id pluginId name position { x y } sizes { resizable current currentSize { width height } tiers { tier width height isCurrent } } theme { tint border text secondaryText tile tileHover accent glossVeil gloss glossBounce glossStreak glossy card highContrast } visible } }";

        var me = await mine.ExecuteAsync<SdkWidgetInfo>(query, "me");
        var them = await theirs.ExecuteAsync<SdkWidgetInfo>(query, "me");

        Assert.Equal(_clock, me.Id);
        Assert.Equal(_otherClock, them.Id);
        Assert.Equal("Clock", me.Name);
        Assert.False(me.Theme.Card);
    }

    [Fact]
    public async Task InvokeMenuItem_RunsADefaultItemOnTheCallersWidget()
    {
        using var client = ClientFor(_clock);

        var ran = await client.ExecuteAsync<bool>("mutation { invokeMenuItem(id: \"remove\") }", "invokeMenuItem");
        var submenu = await client.ExecuteAsync<bool>("mutation { invokeMenuItem(id: \"size\") }", "invokeMenuItem");

        Assert.True(ran);
        Assert.False(submenu);
        Assert.Equal((_clock, "remove"), Assert.Single(_host.Invoked));
    }

    [Fact]
    public async Task ReportMove_ReturnsWhereGlassLedgeActuallyPutTheWidget()
    {
        using var client = ClientFor(_clock);

        var placed = await client.ExecuteAsync<WidgetPosition>("mutation { reportMove(x: -50, y: 300) { x y } }", "reportMove");

        Assert.Equal(new WidgetPosition(0, 300), placed);
    }

    [Fact]
    public async Task WidgetEvents_DeliversWhatTheAppPublishes_ToThatWidgetOnly()
    {
        using var client = ClientFor(_clock);
        using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(10));
        var received = new TaskCompletionSource<JsonElement>();

        var listening = Task.Run(async () =>
        {
            await foreach (var data in client.SubscribeAsync("subscription { widgetEvents { kind menuItemId visible } }", null, timeout.Token))
            {
                received.TrySetResult(data.GetProperty("widgetEvents").Clone());
                break;
            }
        });

        // Keep publishing until the subscription is up: one event for another widget, then the real one.
        while (!received.Task.IsCompleted && !timeout.IsCancellationRequested)
        {
            await _server.PublishAsync(_otherClock, new ApiWidgetEvent(ApiWidgetEventKind.Closing));
            await _server.PublishAsync(_clock, new ApiWidgetEvent(ApiWidgetEventKind.MenuItemClicked, MenuItemId: "refresh"));
            await Task.WhenAny(received.Task, Task.Delay(100));
        }

        var widgetEvent = (await received.Task).Deserialize<GlassLedge.PluginSdk.WidgetEvent>(new JsonSerializerOptions(JsonSerializerDefaults.Web)
        {
            Converters = { new System.Text.Json.Serialization.JsonStringEnumConverter(JsonNamingPolicy.SnakeCaseUpper) },
        })!;
        Assert.Equal(GlassLedge.PluginSdk.WidgetEventKind.MenuItemClicked, widgetEvent.Kind);
        Assert.Equal("refresh", widgetEvent.MenuItemId);
        await listening;
    }

    // ---- The guard ----

    [Fact]
    public async Task ARequestWithoutAToken_IsRefused()
    {
        using var http = new HttpClient();

        var response = await http.PostAsync(_server.Endpoint, Json("{\"query\":\"{ apiVersion }\"}"));

        Assert.Equal(HttpStatusCode.Unauthorized, response.StatusCode);
    }

    [Fact]
    public async Task ARevokedToken_IsRefused()
    {
        var token = _sessions.Issue(new PluginCaller("clock", _clock));
        _sessions.Revoke(token);
        using var client = new GlassLedgeClient(_server.Endpoint, token, _clock, "clock");

        await Assert.ThrowsAsync<GlassLedgeApiException>(() => client.ExecuteAsync("{ apiVersion }"));
    }

    [Fact]
    public async Task ABrowserRequest_IsRefused_EvenWithAToken()
    {
        using var http = new HttpClient();
        using var request = new HttpRequestMessage(HttpMethod.Post, _server.Endpoint) { Content = Json("{\"query\":\"{ apiVersion }\"}") };
        request.Headers.Authorization = new("Bearer", _sessions.Issue(new PluginCaller("clock", _clock)));
        request.Headers.Add("Origin", "https://example.com");

        var response = await http.SendAsync(request);

        Assert.Equal(HttpStatusCode.Forbidden, response.StatusCode);
    }

    [Theory]
    [InlineData("/graphql", "evil.example", false, 400)]
    [InlineData("/graphql", "127.0.0.1", true, 403)]
    [InlineData("/other", "127.0.0.1", false, 404)]
    [InlineData("/graphql", "localhost", false, 401)]
    public void Check_RefusesRequestsThatArentFromAPluginProgram(string path, string host, bool hasOrigin, int expected)
    {
        Assert.Equal(expected, PluginApiServer.Check(path, host, hasOrigin, "Bearer glp_unknown", _sessions, out _));
    }

    [Fact]
    public void Check_LetsAKnownTokenThrough_AsItsWidget()
    {
        var token = _sessions.Issue(new PluginCaller("clock", _clock));

        Assert.Null(PluginApiServer.Check("/graphql", "127.0.0.1", false, $"Bearer {token}", _sessions, out var caller));
        Assert.Equal(_clock, caller!.WidgetId);
    }

    private static StringContent Json(string body) => new(body, Encoding.UTF8, "application/json");
}
