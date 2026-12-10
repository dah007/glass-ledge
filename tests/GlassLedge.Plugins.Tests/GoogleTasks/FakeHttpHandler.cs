using System.Net;
using System.Net.Http;

namespace GlassLedge.Plugins.Tests.GoogleTasks;

/// <summary>Records requests and answers them from a queue, so HTTP code can be tested without a network.</summary>
internal sealed class FakeHttpHandler : HttpMessageHandler
{
    private readonly Queue<(HttpStatusCode Status, string Body)> _responses = new();

    internal sealed record Seen(HttpMethod Method, Uri Uri, string? Authorization, string Body);

    internal List<Seen> Requests { get; } = [];

    internal void Respond(HttpStatusCode status, string body) => _responses.Enqueue((status, body));

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var body = request.Content is null ? "" : await request.Content.ReadAsStringAsync(ct);
        Requests.Add(new Seen(request.Method, request.RequestUri!, request.Headers.Authorization?.ToString(), body));
        var (status, text) = _responses.Count > 0 ? _responses.Dequeue() : (HttpStatusCode.OK, "{}");
        return new HttpResponseMessage(status) { Content = new StringContent(text) };
    }
}
