using System.Net;
using GlassLedge.Core.Services;
using HotChocolate.AspNetCore;
using HotChocolate.AspNetCore.Subscriptions;
using HotChocolate.AspNetCore.Subscriptions.Protocols;
using HotChocolate.Execution;
using HotChocolate.Subscriptions;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Hosting.Server;
using Microsoft.AspNetCore.Hosting.Server.Features;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

namespace GlassLedge.App.Api;

/// <summary>
/// The plugin API's web server: GraphQL over HTTP and WebSocket at <c>/graphql</c>, on 127.0.0.1 with a port
/// Windows picks. Only the plugin programs GlassLedge started can use it: every request needs a widget's token.
/// <para>
/// Before GraphQL sees a request, <see cref="GuardAsync"/> turns away anything that isn't for this server by
/// name (a web page using DNS rebinding to reach 127.0.0.1), anything a browser sends on a page's behalf (it
/// carries an <c>Origin</c> header), and anything without a known token.
/// </para>
/// </summary>
internal sealed class PluginApiServer : IAsyncDisposable
{
    internal const string Path = "/graphql";
    private const string CallerItem = "glassledge.caller";

    private readonly WebApplication _web;
    private readonly ITopicEventSender _events;

    private PluginApiServer(WebApplication web, Uri endpoint)
    {
        _web = web;
        Endpoint = endpoint;
        _events = web.Services.GetRequiredService<ITopicEventSender>();
    }

    /// <summary>The address plugins call, for example <c>http://127.0.0.1:51234/graphql</c>.</summary>
    internal Uri Endpoint { get; }

    /// <summary>Starts the server. Takes about a quarter of a second, so it is only started once plugins are allowed.</summary>
    internal static async Task<PluginApiServer> StartAsync(IPluginApiHost host, PluginSessions sessions)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.Logging.ClearProviders();
        builder.WebHost.UseKestrel(options => options.Listen(IPAddress.Loopback, 0));

        builder.Services.AddSingleton(host);
        builder.Services.AddSingleton(sessions);
        builder.Services
            .AddGraphQLServer()
            .AddPluginApiSchema()
            .AddHttpRequestInterceptor<CallerHttpInterceptor>()
            .AddSocketSessionInterceptor<CallerSocketInterceptor>();

        var web = builder.Build();
        web.UseWebSockets();
        web.Use((context, next) => GuardAsync(context, next, sessions));
        web.MapGraphQL(Path).WithOptions(options => options.Tool.Enable = false);

        await web.StartAsync().ConfigureAwait(false);

        var address = web.Services.GetRequiredService<IServer>().Features.Get<IServerAddressesFeature>()!.Addresses.First();
        var port = new Uri(address).Port;
        return new PluginApiServer(web, new Uri($"http://127.0.0.1:{port}{Path}"));
    }

    /// <summary>Sends an event to one widget's program, if it is listening.</summary>
    internal ValueTask PublishAsync(Guid widgetId, WidgetEvent widgetEvent) =>
        _events.SendAsync(PluginApiSchema.Topic(widgetId), widgetEvent);

    public async ValueTask DisposeAsync()
    {
        using var stopping = new CancellationTokenSource(TimeSpan.FromSeconds(1));
        await _web.StopAsync(stopping.Token).ConfigureAwait(false);
        await _web.DisposeAsync().ConfigureAwait(false);
    }

    /// <summary>
    /// Decides whether a request reaches GraphQL at all. Public for the tests through <see cref="Check"/>, which
    /// holds the rules without the ASP.NET Core plumbing.
    /// </summary>
    private static async Task GuardAsync(HttpContext context, Microsoft.AspNetCore.Http.RequestDelegate next, PluginSessions sessions)
    {
        var refusal = Check(
            context.Request.Path,
            context.Request.Host.Host,
            context.Request.Headers.Origin.Count > 0,
            context.Request.Headers.Authorization.ToString(),
            sessions,
            out var caller);

        if (refusal is { } status)
        {
            context.Response.StatusCode = status;
            return;
        }

        context.Items[CallerItem] = caller;
        await next(context).ConfigureAwait(false);
    }

    /// <summary>
    /// The guard's rules. Returns the HTTP status to refuse with, or null (and the caller) to let the request through.
    /// </summary>
    internal static int? Check(string? path, string? host, bool hasOrigin, string? authorization, PluginSessions sessions, out PluginCaller? caller)
    {
        caller = null;
        if (!string.Equals(path, Path, StringComparison.OrdinalIgnoreCase))
        {
            return StatusCodes.Status404NotFound;
        }

        // A web page can point a name it controls at 127.0.0.1; its requests then carry that name, not ours.
        if (host is not ("127.0.0.1" or "localhost"))
        {
            return StatusCodes.Status400BadRequest;
        }

        // Plugin programs don't send Origin; browsers always do on cross-site requests and WebSocket upgrades.
        if (hasOrigin)
        {
            return StatusCodes.Status403Forbidden;
        }

        caller = sessions.Find(PluginSessions.TokenFromAuthorizationHeader(authorization));
        return caller is null ? StatusCodes.Status401Unauthorized : null;
    }

    /// <summary>Copies the caller the guard found into the GraphQL request, for HTTP requests.</summary>
    private sealed class CallerHttpInterceptor : DefaultHttpRequestInterceptor
    {
        public override ValueTask OnCreateAsync(HttpContext context, IRequestExecutor requestExecutor, OperationRequestBuilder requestBuilder, CancellationToken cancellationToken)
        {
            requestBuilder.SetGlobalState(PluginApiSchema.CallerKey, context.Items[CallerItem]);
            return base.OnCreateAsync(context, requestExecutor, requestBuilder, cancellationToken);
        }
    }

    /// <summary>The same, for operations sent over the WebSocket (subscriptions).</summary>
    private sealed class CallerSocketInterceptor : DefaultSocketSessionInterceptor
    {
        public override ValueTask OnRequestAsync(ISocketSession session, string operationSessionId, OperationRequestBuilder requestBuilder, CancellationToken cancellationToken)
        {
            requestBuilder.SetGlobalState(PluginApiSchema.CallerKey, session.Connection.HttpContext.Items[CallerItem]);
            return base.OnRequestAsync(session, operationSessionId, requestBuilder, cancellationToken);
        }
    }
}
