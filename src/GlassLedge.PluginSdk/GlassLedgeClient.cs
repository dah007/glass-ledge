using System.IO;
using System.Net.Http;
using System.Net.Http.Headers;
using System.Net.WebSockets;
using System.Runtime.CompilerServices;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace GlassLedge.PluginSdk;

/// <summary>GlassLedge answered a GraphQL request with errors. <see cref="Exception.Message"/> joins them.</summary>
public sealed class GlassLedgeApiException(string message) : Exception(message);

/// <summary>
/// A small GraphQL client for GlassLedge's plugin API: queries and mutations over HTTP, subscriptions over a
/// WebSocket (the standard <c>graphql-transport-ws</c> protocol). Every request carries this widget's token.
/// <para>
/// Most plugins never use this directly: <see cref="PluginApp.Run"/> and <see cref="IWidgetSession"/> cover
/// the usual calls. Use <see cref="ExecuteAsync"/> for anything else in the schema (docs/plugins/graphql-api.md).
/// </para>
/// </summary>
public sealed class GlassLedgeClient : IDisposable
{
    private readonly HttpClient _http;
    private readonly string _token;

    /// <summary>Talks to <paramref name="endpoint"/> as the widget that holds <paramref name="token"/>.</summary>
    public GlassLedgeClient(Uri endpoint, string token, Guid widgetId, string pluginId, HttpMessageHandler? handler = null)
    {
        ArgumentNullException.ThrowIfNull(endpoint);
        ArgumentException.ThrowIfNullOrEmpty(token);

        Endpoint = endpoint;
        WidgetId = widgetId;
        PluginId = pluginId;
        _token = token;
        _http = handler is null ? new HttpClient() : new HttpClient(handler);
        _http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token);
    }

    /// <summary>The GraphQL endpoint, for example <c>http://127.0.0.1:51234/graphql</c>.</summary>
    public Uri Endpoint { get; }

    /// <summary>The widget this copy of the plugin's program draws.</summary>
    public Guid WidgetId { get; }

    /// <summary>The plugin's id from plugin.json.</summary>
    public string PluginId { get; }

    /// <summary>
    /// Reads the endpoint, token and ids GlassLedge put in this process's environment when it started it.
    /// Returns null when they're missing: the program wasn't started by GlassLedge.
    /// </summary>
    public static GlassLedgeClient? FromEnvironment()
    {
        var url = Environment.GetEnvironmentVariable(PluginApiInfo.ApiUrlVariable);
        var token = Environment.GetEnvironmentVariable(PluginApiInfo.TokenVariable);
        var widget = Environment.GetEnvironmentVariable(PluginApiInfo.WidgetIdVariable);
        var plugin = Environment.GetEnvironmentVariable(PluginApiInfo.PluginIdVariable) ?? "";

        return Uri.TryCreate(url, UriKind.Absolute, out var endpoint)
            && !string.IsNullOrEmpty(token)
            && Guid.TryParse(widget, out var widgetId)
            ? new GlassLedgeClient(endpoint, token, widgetId, plugin)
            : null;
    }

    /// <summary>Sends a query or mutation and returns its <c>data</c>. Throws <see cref="GlassLedgeApiException"/> on GraphQL errors.</summary>
    public async Task<JsonElement> ExecuteAsync(string query, object? variables = null, CancellationToken cancellationToken = default)
    {
        var body = JsonSerializer.Serialize(new { query, variables }, ApiJson.Options);
        using var content = new StringContent(body, Encoding.UTF8, "application/json");
        using var response = await _http.PostAsync(Endpoint, content, cancellationToken).ConfigureAwait(false);
        var text = await response.Content.ReadAsStringAsync(cancellationToken).ConfigureAwait(false);

        if (string.IsNullOrWhiteSpace(text))
        {
            throw new GlassLedgeApiException($"GlassLedge answered {(int)response.StatusCode} {response.ReasonPhrase} with no body.");
        }

        using var document = JsonDocument.Parse(text);
        return DataOrThrow(document.RootElement);
    }

    /// <summary>Sends a query or mutation and reads one field of its <c>data</c> as <typeparamref name="T"/>.</summary>
    public async Task<T> ExecuteAsync<T>(string query, string field, object? variables = null, CancellationToken cancellationToken = default)
    {
        var data = await ExecuteAsync(query, variables, cancellationToken).ConfigureAwait(false);
        return data.GetProperty(field).Deserialize<T>(ApiJson.Options)
            ?? throw new GlassLedgeApiException($"GlassLedge returned no \"{field}\".");
    }

    /// <summary>
    /// Runs a subscription and yields each event's <c>data</c> until GlassLedge ends it, the connection drops or
    /// <paramref name="cancellationToken"/> is cancelled. A dropped connection ends the sequence normally; it
    /// usually means GlassLedge has exited.
    /// </summary>
    public async IAsyncEnumerable<JsonElement> SubscribeAsync(
        string query,
        object? variables = null,
        [EnumeratorCancellation] CancellationToken cancellationToken = default)
    {
        using var socket = new ClientWebSocket();
        socket.Options.AddSubProtocol("graphql-transport-ws");
        socket.Options.SetRequestHeader("Authorization", $"Bearer {_token}");

        var socketUri = new UriBuilder(Endpoint) { Scheme = Endpoint.Scheme == "https" ? "wss" : "ws" }.Uri;
        await socket.ConnectAsync(socketUri, cancellationToken).ConfigureAwait(false);

        await SendAsync(socket, new { type = "connection_init", payload = new { } }, cancellationToken).ConfigureAwait(false);
        var ack = await ReceiveAsync(socket, cancellationToken).ConfigureAwait(false);
        if (ack?["type"]?.GetValue<string>() != "connection_ack")
        {
            throw new GlassLedgeApiException("GlassLedge refused the event connection.");
        }

        await SendAsync(socket, new { id = "1", type = "subscribe", payload = new { query, variables } }, cancellationToken).ConfigureAwait(false);

        while (!cancellationToken.IsCancellationRequested)
        {
            JsonNode? message;
            try
            {
                message = await ReceiveAsync(socket, cancellationToken).ConfigureAwait(false);
            }
            catch (WebSocketException)
            {
                yield break; // GlassLedge went away
            }

            if (message is null)
            {
                yield break; // closed
            }

            switch (message["type"]?.GetValue<string>())
            {
                case "ping":
                    await SendAsync(socket, new { type = "pong" }, cancellationToken).ConfigureAwait(false);
                    break;

                case "next":
                    using (var document = JsonDocument.Parse(message["payload"]!.ToJsonString()))
                    {
                        yield return DataOrThrow(document.RootElement);
                    }

                    break;

                case "error":
                    throw new GlassLedgeApiException(JoinErrors(message["payload"]?.ToJsonString() ?? "[]"));

                case "complete":
                    yield break;
            }
        }
    }

    /// <summary>Releases the HTTP connection.</summary>
    public void Dispose() => _http.Dispose();

    private static JsonElement DataOrThrow(JsonElement root)
    {
        if (root.TryGetProperty("errors", out var errors) && errors.ValueKind == JsonValueKind.Array && errors.GetArrayLength() > 0)
        {
            throw new GlassLedgeApiException(JoinErrors(errors.GetRawText()));
        }

        return root.TryGetProperty("data", out var data) && data.ValueKind == JsonValueKind.Object
            ? data.Clone()
            : throw new GlassLedgeApiException("GlassLedge's answer had no data.");
    }

    private static string JoinErrors(string errorsJson)
    {
        using var document = JsonDocument.Parse(errorsJson);
        var messages = document.RootElement.ValueKind == JsonValueKind.Array
            ? document.RootElement.EnumerateArray()
                .Select(error => error.TryGetProperty("message", out var m) ? m.GetString() : null)
                .Where(m => !string.IsNullOrEmpty(m))
            : [];
        var joined = string.Join(" ", messages);
        return joined.Length > 0 ? joined : "GlassLedge reported an error.";
    }

    private static Task SendAsync(ClientWebSocket socket, object message, CancellationToken cancellationToken)
    {
        var bytes = JsonSerializer.SerializeToUtf8Bytes(message, ApiJson.Options);
        return socket.SendAsync(bytes, WebSocketMessageType.Text, endOfMessage: true, cancellationToken);
    }

    private static async Task<JsonNode?> ReceiveAsync(ClientWebSocket socket, CancellationToken cancellationToken)
    {
        var buffer = new byte[16 * 1024];
        using var message = new MemoryStream();
        while (true)
        {
            var result = await socket.ReceiveAsync(buffer, cancellationToken).ConfigureAwait(false);
            if (result.MessageType == WebSocketMessageType.Close)
            {
                return null;
            }

            message.Write(buffer, 0, result.Count);
            if (result.EndOfMessage)
            {
                return JsonNode.Parse(message.ToArray());
            }
        }
    }
}
