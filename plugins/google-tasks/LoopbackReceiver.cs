using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;

namespace GlassLedge.Plugins.GoogleTasks;

/// <summary>
/// Listens on <c>http://127.0.0.1:&lt;free port&gt;/</c> for the one request Google's sign-in page sends back
/// to the widget, as Google's desktop-app guide describes ("loopback IP address" redirect).
/// <para>
/// A raw <see cref="TcpListener"/> rather than <see cref="HttpListener"/>: HttpListener goes through
/// Windows' HTTP.sys, which can demand a URL reservation (admin rights) for some addresses. A socket on the
/// loopback address never does, and only programs on this computer can reach it.
/// </para>
/// </summary>
internal sealed class LoopbackReceiver : IDisposable
{
    private const string DoneHtml =
        "<!doctype html><meta charset=utf-8><title>GlassLedge</title>" +
        "<body style=\"font-family:Segoe UI,sans-serif;text-align:center;padding-top:4em\">" +
        "<h2>{0}</h2><p>You can close this tab and go back to your desktop.</p></body>";

    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);

    internal LoopbackReceiver()
    {
        _listener.Start();
        var port = ((IPEndPoint)_listener.LocalEndpoint).Port;
        RedirectUri = new Uri($"http://127.0.0.1:{port}/");
    }

    /// <summary>The address to give Google as <c>redirect_uri</c>.</summary>
    internal Uri RedirectUri { get; }

    /// <summary>
    /// Waits for the browser to come back with the sign-in result, answers it with a short "you can close
    /// this tab" page, and returns the query parameters. Requests without a result (a browser asking for
    /// <c>/favicon.ico</c>, say) get a 404 and the wait goes on.
    /// </summary>
    internal async Task<IReadOnlyDictionary<string, string>> WaitForCallbackAsync(CancellationToken ct)
    {
        while (true)
        {
            using var client = await _listener.AcceptTcpClientAsync(ct).ConfigureAwait(false);
            await using var stream = client.GetStream();
            using var reader = new StreamReader(stream, Encoding.ASCII, leaveOpen: true);

            var requestLine = await reader.ReadLineAsync(ct).ConfigureAwait(false) ?? "";
            // Read (and ignore) the headers, up to the blank line that ends them.
            while (!string.IsNullOrEmpty(await reader.ReadLineAsync(ct).ConfigureAwait(false)))
            {
            }

            var query = ParseQuery(RequestTarget(requestLine) ?? "");
            if (query.ContainsKey("code") || query.ContainsKey("error"))
            {
                var heading = query.ContainsKey("code") ? "You're signed in to Google Tasks." : "Sign-in didn't finish.";
                await RespondAsync(stream, "200 OK", string.Format(DoneHtml, heading), ct).ConfigureAwait(false);
                return query;
            }

            await RespondAsync(stream, "404 Not Found", "", ct).ConfigureAwait(false);
        }
    }

    public void Dispose() => _listener.Stop();

    /// <summary>Picks the target out of an HTTP request line: <c>GET /?code=x HTTP/1.1</c> gives <c>/?code=x</c>.</summary>
    internal static string? RequestTarget(string requestLine)
    {
        var parts = requestLine.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length >= 2 && parts[0] == "GET" ? parts[1] : null;
    }

    /// <summary>Decodes the query string of a request target into name/value pairs. Later duplicates win.</summary>
    internal static Dictionary<string, string> ParseQuery(string target)
    {
        var result = new Dictionary<string, string>(StringComparer.Ordinal);
        var q = target.IndexOf('?');
        if (q < 0)
        {
            return result;
        }

        foreach (var pair in target[(q + 1)..].Split('&', StringSplitOptions.RemoveEmptyEntries))
        {
            var eq = pair.IndexOf('=');
            var name = Decode(eq < 0 ? pair : pair[..eq]);
            var value = eq < 0 ? "" : Decode(pair[(eq + 1)..]);
            result[name] = value;
        }

        return result;
    }

    private static string Decode(string s) => Uri.UnescapeDataString(s.Replace('+', ' '));

    private static async Task RespondAsync(Stream stream, string status, string html, CancellationToken ct)
    {
        var body = Encoding.UTF8.GetBytes(html);
        var head = Encoding.ASCII.GetBytes(
            $"HTTP/1.1 {status}\r\nContent-Type: text/html; charset=utf-8\r\nContent-Length: {body.Length}\r\nConnection: close\r\n\r\n");
        await stream.WriteAsync(head, ct).ConfigureAwait(false);
        await stream.WriteAsync(body, ct).ConfigureAwait(false);
        await stream.FlushAsync(ct).ConfigureAwait(false);
    }
}
