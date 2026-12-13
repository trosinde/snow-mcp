using System.Net;
using System.Net.Sockets;
using System.Text;

namespace SnowMcp.Tests;

/// <summary>
/// A local stand-in for a ServiceNow instance on <c>http://127.0.0.1:&lt;port&gt;</c>: <c>/sp</c> sets a session
/// cookie and <c>window.g_ck</c>; <c>/api/now/ui/user/current_user</c> answers 200 only with both. Records what
/// arrived, never sends real data. Used by the real-Edge tests on Windows.
/// </summary>
internal sealed class FakeInstance : IDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private readonly CancellationTokenSource _stop = new();
    private int _apiCalls;
    private int _pageLoads;
    private int _unauthorizedLeft;

    public FakeInstance()
    {
        _listener.Start();
        _ = Task.Run(AcceptLoopAsync);
    }

    public Uri Url => new($"http://127.0.0.1:{((IPEndPoint)_listener.LocalEndpoint).Port}/");

    /// <summary>Token value in the page; tests check it never leaves Edge.</summary>
    public string Token { get; } = "tok-" + Guid.NewGuid().ToString("N");

    public string Cookie { get; } = "ck-" + Guid.NewGuid().ToString("N");

    public int ApiCalls => Volatile.Read(ref _apiCalls);

    public int PageLoads => Volatile.Read(ref _pageLoads);

    public bool AlwaysUnauthorized { get; set; }

    /// <summary>The portal shows a confirmation page until <see cref="Confirmed"/> is set (MFA).</summary>
    public bool RequireConfirmation { get; set; }

    public volatile bool Confirmed;

    public volatile bool SawToken;

    public volatile bool SawCookie;

    /// <summary>Extra JSON answers by path (without query); served only with the session cookie and token.</summary>
    public System.Collections.Concurrent.ConcurrentDictionary<string, string> Api { get; } = new(StringComparer.Ordinal);

    /// <summary>Paths with query of every request, in arrival order.</summary>
    public System.Collections.Concurrent.ConcurrentQueue<string> Requests { get; } = new();

    public void UnauthorizedTimes(int times) => Volatile.Write(ref _unauthorizedLeft, times);

    private async Task AcceptLoopAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            TcpClient client;
            try
            {
                client = await _listener.AcceptTcpClientAsync(_stop.Token);
            }
            catch (Exception ex) when (ex is OperationCanceledException or ObjectDisposedException or SocketException)
            {
                return;
            }

            _ = Task.Run(() => ServeAsync(client));
        }
    }

    private async Task ServeAsync(TcpClient client)
    {
        using (client)
        {
            try
            {
                var stream = client.GetStream();
                var reader = new StreamReader(stream, Encoding.ASCII, false, 8192, leaveOpen: true);
                var requestLine = await reader.ReadLineAsync(_stop.Token);
                if (requestLine is null)
                {
                    return;
                }

                var headers = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                while (await reader.ReadLineAsync(_stop.Token) is { Length: > 0 } line)
                {
                    var colon = line.IndexOf(':', StringComparison.Ordinal);
                    if (colon > 0)
                    {
                        headers[line[..colon].Trim()] = line[(colon + 1)..].Trim();
                    }
                }

                if (headers.TryGetValue("Content-Length", out var len) && int.TryParse(len, out var n) && n > 0)
                {
                    var body = new char[n];
                    await reader.ReadBlockAsync(body, _stop.Token);
                }

                var path = requestLine.Split(' ')[1];
                Requests.Enqueue(path);
                var (status, type, content, extra) = Route(path.Split('?')[0], headers);
                var bytes = Encoding.UTF8.GetBytes(content);
                var head = $"HTTP/1.1 {status} X\r\nContent-Type: {type}\r\nContent-Length: {bytes.Length}\r\nCache-Control: no-store\r\nConnection: close\r\n{extra}\r\n";
                await stream.WriteAsync(Encoding.ASCII.GetBytes(head), _stop.Token);
                await stream.WriteAsync(bytes, _stop.Token);
            }
            catch (Exception ex) when (ex is IOException or OperationCanceledException or ObjectDisposedException)
            {
            }
        }
    }

    private (int Status, string Type, string Body, string Extra) Route(string path, Dictionary<string, string> headers)
    {
        switch (path)
        {
            case "/sp":
                Interlocked.Increment(ref _pageLoads);
                if (RequireConfirmation && !Confirmed)
                {
                    return (200, "text/html", """
                        <html><body>Confirm sign-in
                        <script>setInterval(() => fetch('/mfa-state').then(r => r.text()).then(t => { if (t === 'ok') location.reload(); }), 300);</script>
                        </body></html>
                        """, "");
                }

                return (200, "text/html", $"<html><body>Portal<script>window.g_ck = '{Token}';</script></body></html>",
                    $"Set-Cookie: glide_session={Cookie}; Path=/; HttpOnly\r\n");
            case "/mfa-state":
                return (200, "text/plain", Confirmed ? "ok" : "wait", "");
            case "/api/now/ui/user/current_user":
                Interlocked.Increment(ref _apiCalls);
                var token = headers.TryGetValue("X-UserToken", out var t) && t == Token;
                var cookie = headers.TryGetValue("Cookie", out var c) && c.Contains($"glide_session={Cookie}", StringComparison.Ordinal);
                SawToken |= token;
                SawCookie |= cookie;
                if (AlwaysUnauthorized || Interlocked.Decrement(ref _unauthorizedLeft) >= 0 || !token || !cookie)
                {
                    return (401, "application/json", """{"error":{"message":"User Not Authenticated"}}""", "");
                }

                return (200, "application/json", """{"result":{"user_name":"max.muster","user_display_name":"Max Muster"}}""", "");
            default:
                if (Api.TryGetValue(path, out var json))
                {
                    var hasToken = headers.TryGetValue("X-UserToken", out var at) && at == Token;
                    var hasCookie = headers.TryGetValue("Cookie", out var ac) && ac.Contains($"glide_session={Cookie}", StringComparison.Ordinal);
                    SawToken |= hasToken;
                    SawCookie |= hasCookie;
                    return hasToken && hasCookie
                        ? (200, "application/json", json, "")
                        : (401, "application/json", """{"error":{"message":"User Not Authenticated"}}""", "");
                }

                return (404, "text/plain", "not found", "");
        }
    }

    public void Dispose()
    {
        _stop.Cancel();
        _listener.Stop();
        _listener.Dispose();
        _stop.Dispose();
    }
}
