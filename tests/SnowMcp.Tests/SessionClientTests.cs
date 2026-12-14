using System.IO.Pipelines;
using SnowMcp.Core.Session;

namespace SnowMcp.Tests;

public class SessionClientTests
{
    /// <summary>A connected in-memory pair; the server side answers with <paramref name="answer"/>.</summary>
    internal static Duplex Connect(Func<SessionRequest, SessionResponse?> answer)
    {
        var toServer = new Pipe();
        var toClient = new Pipe();
        var server = new Duplex(toServer.Reader.AsStream(), toClient.Writer.AsStream());
        _ = Task.Run(async () =>
        {
            try
            {
                var reader = new SessionLineReader(server);
                while (await reader.ReadLineAsync(CancellationToken.None) is { } line)
                {
                    var request = SessionProtocol.Deserialize<SessionRequest>(line)!;
                    if (answer(request) is { } response)
                    {
                        await SessionProtocol.WriteAsync(server, response with { Id = request.Id }, CancellationToken.None);
                    }
                }
            }
            catch (IOException)
            {
                // The answer function may end the connection, as a crashed service would.
                await server.DisposeAsync();
            }
        });
        return new Duplex(toClient.Reader.AsStream(), toServer.Writer.AsStream());
    }

    internal sealed class Connector(Func<int, Stream?> connect) : IPipeConnector
    {
        public int Attempts { get; private set; }

        public Task<Stream?> TryConnectAsync(TimeSpan timeout, CancellationToken cancellationToken) => Task.FromResult(connect(++Attempts));
    }

    internal sealed class Starter(Exception? error = null) : IServiceStarter
    {
        public int Starts { get; private set; }

        public void Start()
        {
            Starts++;
            if (error is not null)
            {
                throw error;
            }
        }
    }

    private static readonly Func<SessionRequest, SessionResponse?> Pong = _ => new SessionResponse { Ok = true };

    [Fact]
    public async Task Running_service_is_used_without_a_start()
    {
        var starter = new Starter();
        await using var client = await SessionClient.ConnectAsync(new Connector(_ => Connect(Pong)), starter, TimeProvider.System, TestContext.Current.CancellationToken);
        Assert.Equal(0, starter.Starts);
    }

    [Fact]
    public async Task Missing_service_is_started_and_pinged()
    {
        var starter = new Starter();
        var connector = new Connector(n => n < 3 ? null : Connect(Pong));
        await using var client = await SessionClient.ConnectAsync(connector, starter, TimeProvider.System, TestContext.Current.CancellationToken);
        Assert.Equal(1, starter.Starts);
        Assert.Equal(3, connector.Attempts);
        var r = await client.SendAsync(new SessionRequest { Op = SessionOps.Status }, TestContext.Current.CancellationToken);
        Assert.True(r.Ok);
    }

    [Fact]
    public async Task Start_failure_names_the_cause()
    {
        var ex = await Assert.ThrowsAsync<SessionException>(() => SessionClient.ConnectAsync(
            new Connector(_ => null), new Starter(new FileNotFoundException("snow-mcp.exe not found")), TimeProvider.System, TestContext.Current.CancellationToken));
        Assert.Equal("Snow MCP session service did not answer within 15 s: snow-mcp.exe not found", ex.Message);
    }

    [Fact]
    public async Task Pipe_that_never_opens_fails_after_15_seconds()
    {
        var time = new SteppingTime();
        var ex = await Assert.ThrowsAsync<SessionException>(() => SessionClient.ConnectAsync(
            new Connector(_ => { time.Step(TimeSpan.FromSeconds(1)); return null; }), new Starter(), time, TestContext.Current.CancellationToken));
        Assert.Equal("Snow MCP session service did not answer within 15 s: the pipe did not open", ex.Message);
    }

    [Fact]
    public async Task Service_that_does_not_answer_the_ping_fails()
    {
        var time = new SteppingTime();
        var ex = await Assert.ThrowsAsync<SessionException>(() => SessionClient.ConnectAsync(
            new Connector(_ => { time.Step(TimeSpan.FromSeconds(14.9)); return Connect(_ => null); }), new Starter(), time, TestContext.Current.CancellationToken));
        Assert.Equal("Snow MCP session service did not answer within 15 s: no answer to ping", ex.Message);
    }

    [Fact]
    public async Task Requests_on_one_connection_do_not_wait_for_each_other()
    {
        var ct = TestContext.Current.CancellationToken;
        await using var client = await SessionClient.ConnectAsync(
            new Connector(_ => Connect(r => r.Op == SessionOps.Call ? null : new SessionResponse { Ok = true, State = "SigningIn" })),
            new Starter(), TimeProvider.System, ct);
        using var cancel = CancellationTokenSource.CreateLinkedTokenSource(ct);
        var call = client.SendAsync(new SessionRequest { Op = SessionOps.Call, Method = "GET", Path = "/api/x" }, cancel.Token);

        var status = await client.SendAsync(new SessionRequest { Op = SessionOps.Status }, ct).WaitAsync(TimeSpan.FromSeconds(5), ct);

        Assert.Equal("SigningIn", status.State);
        Assert.False(call.IsCompleted);
        await cancel.CancelAsync();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => call);
    }

    [Fact]
    public async Task Status_without_service_returns_null_and_starts_nothing()
    {
        var ct = TestContext.Current.CancellationToken;
        var starter = new Starter();
        var connector = new Connector(_ => null);
        await using (var api = new SessionSnowApi(connector, starter, TimeProvider.System))
        {
            Assert.Null(await api.StatusAsync(ct));
            Assert.Null(await api.StatusAsync(ct));
        }

        Assert.Equal(0, starter.Starts);
        Assert.Equal(2, connector.Attempts);

        // A running service answers, and its connection is kept for the next status.
        var running = new Connector(_ => Connect(_ => new SessionResponse { Ok = true, State = "Running", Clients = 2, Host = "snow.example.local" }));
        await using var api2 = new SessionSnowApi(running, starter, TimeProvider.System);
        Assert.Equal(new SessionStatus("Running", 2, "snow.example.local"), await api2.StatusAsync(ct));
        Assert.Equal(new SessionStatus("Running", 2, "snow.example.local"), await api2.StatusAsync(ct));
        Assert.Equal(1, running.Attempts);
        Assert.Equal(0, starter.Starts);
    }

    [Fact]
    public async Task Forget_and_stop_start_the_service()
    {
        var ct = TestContext.Current.CancellationToken;
        var ops = new System.Collections.Concurrent.ConcurrentQueue<string>();
        var starter = new Starter();
        var connector = new Connector(n => n < 2 ? null : Connect(r =>
        {
            ops.Enqueue(r.Op);
            return r.Op == SessionOps.StopEdge && ops.Count(o => o == SessionOps.StopEdge) > 1
                ? SessionResponse.Fail(0, "Microsoft Edge not found")
                : new SessionResponse { Ok = true };
        }));
        await using var api = new SessionSnowApi(connector, starter, TimeProvider.System);

        await api.ForgetSessionAsync(ct);
        await api.StopEdgeAsync(ct);
        var ex = await Assert.ThrowsAsync<SessionException>(() => api.StopEdgeAsync(ct));

        Assert.Equal("Microsoft Edge not found", ex.Message);
        Assert.Equal(1, starter.Starts);
        Assert.Equal([SessionOps.Ping, SessionOps.ForgetSession, SessionOps.StopEdge, SessionOps.StopEdge], ops);
    }

    /// <summary>Real time for delays, but the clock can jump forward.</summary>
    private sealed class SteppingTime : TimeProvider
    {
        private TimeSpan _offset;

        public void Step(TimeSpan by) => _offset += by;

        public override DateTimeOffset GetUtcNow() => base.GetUtcNow() + _offset;
    }

    internal sealed class Duplex(Stream read, Stream write) : Stream
    {
        public override bool CanRead => true;
        public override bool CanSeek => false;
        public override bool CanWrite => true;
        public override long Length => throw new NotSupportedException();
        public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override void Flush() => write.Flush();
        public override Task FlushAsync(CancellationToken cancellationToken) => write.FlushAsync(cancellationToken);
        public override int Read(byte[] buffer, int offset, int count) => read.Read(buffer, offset, count);
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken cancellationToken = default) => read.ReadAsync(buffer, cancellationToken);
        public override void Write(byte[] buffer, int offset, int count) => write.Write(buffer, offset, count);
        public override ValueTask WriteAsync(ReadOnlyMemory<byte> buffer, CancellationToken cancellationToken = default) => write.WriteAsync(buffer, cancellationToken);
        public override long Seek(long offset, SeekOrigin origin) => throw new NotSupportedException();
        public override void SetLength(long value) => throw new NotSupportedException();

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                read.Dispose();
                write.Dispose();
            }

            base.Dispose(disposing);
        }
    }
}
