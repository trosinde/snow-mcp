using System.Net;
using System.Net.Sockets;
using System.Net.WebSockets;
using System.Text;
using System.Text.Json.Nodes;
using SnowMcp.Core.Edge;

namespace SnowMcp.Tests;

/// <summary>CDP client against an in-process WebSocket peer (no Edge needed).</summary>
public sealed class CdpClientTests : IAsyncDisposable
{
    private readonly TcpListener _listener = new(IPAddress.Loopback, 0);
    private WebSocket? _server;
    private TcpClient? _tcp;
    private Socket? _accepted;

    private async Task<CdpClient> ConnectAsync()
    {
        _listener.Start();
        _tcp = new TcpClient();
        await _tcp.ConnectAsync(IPAddress.Loopback, ((IPEndPoint)_listener.LocalEndpoint).Port, TestContext.Current.CancellationToken);
        _accepted = await _listener.AcceptSocketAsync(TestContext.Current.CancellationToken);
        _server = WebSocket.CreateFromStream(new NetworkStream(_accepted, ownsSocket: false), isServer: true, subProtocol: null, keepAliveInterval: TimeSpan.Zero);
        var client = WebSocket.CreateFromStream(_tcp.GetStream(), isServer: false, subProtocol: null, keepAliveInterval: TimeSpan.Zero);
        return new CdpClient(client) { Timeout = TimeSpan.FromSeconds(2) };
    }

    private async Task<JsonObject> ReceiveAsync()
    {
        var buffer = new byte[64 * 1024];
        var r = await _server!.ReceiveAsync(buffer, TestContext.Current.CancellationToken);
        return JsonNode.Parse(Encoding.UTF8.GetString(buffer, 0, r.Count))!.AsObject();
    }

    private Task SendAsync(string json) =>
        _server!.SendAsync(Encoding.UTF8.GetBytes(json), WebSocketMessageType.Text, true, TestContext.Current.CancellationToken);

    [Fact]
    public async Task Command_gets_its_own_answer_and_events_are_ignored()
    {
        await using var cdp = await ConnectAsync();
        var call = cdp.SendAsync("Runtime.evaluate", new JsonObject { ["expression"] = "1+1" }, "S1", TestContext.Current.CancellationToken);
        var sent = await ReceiveAsync();
        Assert.Equal("Runtime.evaluate", (string?)sent["method"]);
        Assert.Equal("S1", (string?)sent["sessionId"]);
        await SendAsync("""{"method":"Page.loadEventFired","params":{}}""");
        await SendAsync("{\"id\":" + sent["id"] + ",\"result\":{\"result\":{\"value\":2}}}");
        var result = await call;
        Assert.Equal(2, result.GetProperty("result").GetProperty("value").GetInt32());
    }

    [Fact]
    public async Task Error_answer_throws_CdpException()
    {
        await using var cdp = await ConnectAsync();
        var call = cdp.SendAsync("Page.navigate", cancellationToken: TestContext.Current.CancellationToken);
        var sent = await ReceiveAsync();
        await SendAsync("{\"id\":" + sent["id"] + ",\"error\":{\"code\":-32000,\"message\":\"Cannot navigate\"}}");
        var ex = await Assert.ThrowsAsync<CdpException>(() => call);
        Assert.Equal("Cannot navigate", ex.Message);
    }

    [Fact]
    public async Task Missing_answer_times_out()
    {
        await using var cdp = await ConnectAsync();
        var ex = await Assert.ThrowsAsync<TimeoutException>(() => cdp.SendAsync("Browser.getVersion", cancellationToken: TestContext.Current.CancellationToken));
        Assert.Contains("Browser.getVersion", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Closed_connection_fails_pending_and_later_commands()
    {
        await using var cdp = await ConnectAsync();
        var call = cdp.SendAsync("Browser.getVersion", cancellationToken: TestContext.Current.CancellationToken);
        await ReceiveAsync();
        await _server!.CloseOutputAsync(WebSocketCloseStatus.NormalClosure, null, TestContext.Current.CancellationToken);
        await Assert.ThrowsAsync<IOException>(() => call);
        Assert.True(SpinWait.SpinUntil(() => cdp.IsClosed, 2000));
        await Assert.ThrowsAsync<IOException>(() => cdp.SendAsync("Browser.getVersion", cancellationToken: TestContext.Current.CancellationToken));
    }

    public async ValueTask DisposeAsync()
    {
        _server?.Dispose();
        _tcp?.Dispose();
        _accepted?.Dispose();
        _listener.Stop();
        _listener.Dispose();
        await Task.CompletedTask;
    }
}
