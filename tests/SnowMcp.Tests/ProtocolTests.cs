using System.Text;
using SnowMcp.Core.Session;

namespace SnowMcp.Tests;

public class ProtocolTests
{
    [Fact]
    public async Task Request_and_response_round_trip()
    {
        using var stream = new MemoryStream();
        var request = new SessionRequest { Id = 7, Op = SessionOps.Call, Method = "POST", Path = "/api/x", Body = """{"a":1}""" };
        await SessionProtocol.WriteAsync(stream, request, TestContext.Current.CancellationToken);
        await SessionProtocol.WriteAsync(stream, new SessionResponse { Id = 7, Ok = true, Status = 200, Body = "ü" }, TestContext.Current.CancellationToken);
        stream.Position = 0;

        var reader = new SessionLineReader(stream);
        Assert.Equal(request, SessionProtocol.Deserialize<SessionRequest>((await reader.ReadLineAsync(TestContext.Current.CancellationToken))!));
        var response = SessionProtocol.Deserialize<SessionResponse>((await reader.ReadLineAsync(TestContext.Current.CancellationToken))!);
        Assert.Equal("ü", response!.Body);
        Assert.Null(await reader.ReadLineAsync(TestContext.Current.CancellationToken));
    }

    [Fact]
    public async Task Unknown_operation_is_answered_with_an_error()
    {
        using var timers = new LifecycleTimers(new ManualTimeProvider(), () => SessionTiming.Default, () => { }, () => { });
        var handler = new SessionHandler(new FakeEdgeHost(), () => SnowSettings.Empty, timers, new ListLog());
        var r = await handler.HandleAsync(new SessionRequest { Id = 3, Op = "format" }, TestContext.Current.CancellationToken);
        Assert.False(r.Ok);
        Assert.Equal("Unknown operation 'format'.", r.Error);
    }

    [Fact]
    public async Task Forget_request_is_answered()
    {
        using var timers = new LifecycleTimers(new ManualTimeProvider(), () => SessionTiming.Default, () => { }, () => { });
        var edge = new FakeEdgeHost();
        var log = new ListLog();
        var handler = new SessionHandler(edge, () => FakeEdgeHost.Settings, timers, log);
        await handler.HandleAsync(new SessionRequest { Id = 1, Op = SessionOps.Call, Method = "GET", Path = "/api/now/ui/user/current_user" }, TestContext.Current.CancellationToken);

        var r = await handler.HandleAsync(new SessionRequest { Id = 4, Op = SessionOps.ForgetSession }, TestContext.Current.CancellationToken);

        Assert.True(r.Ok);
        Assert.Equal(4, r.Id);
        Assert.Equal(nameof(EdgeState.Idle), r.State);
        Assert.Equal(1, edge.Forgets);
        Assert.Equal("forgetSession   ", log.Lines[^1]);
        // The service keeps answering.
        var status = await handler.HandleAsync(new SessionRequest { Id = 5, Op = SessionOps.Status }, TestContext.Current.CancellationToken);
        Assert.True(status.Ok);
    }

    [Fact]
    public async Task Forget_failure_names_the_cause()
    {
        using var timers = new LifecycleTimers(new ManualTimeProvider(), () => SessionTiming.Default, () => { }, () => { });
        var edge = new FakeEdgeHost { ForgetFailure = new IOException("Cookies is in use.") };
        var handler = new SessionHandler(edge, () => FakeEdgeHost.Settings, timers, new ListLog());

        var r = await handler.HandleAsync(new SessionRequest { Id = 2, Op = SessionOps.ForgetSession }, TestContext.Current.CancellationToken);

        Assert.False(r.Ok);
        Assert.StartsWith("Edge session could not be removed: ", r.Error, StringComparison.Ordinal);
        Assert.Equal("Edge session could not be removed: Cookies is in use.", r.Error);
        Assert.Equal(EdgeState.Idle, edge.State);
    }

    [Fact]
    public async Task Oversized_message_is_refused()
    {
        var big = new byte[SessionProtocol.MaxMessageBytes + 10];
        Array.Fill(big, (byte)'a');
        using var stream = new MemoryStream(big);
        await Assert.ThrowsAsync<InvalidDataException>(() => new SessionLineReader(stream).ReadLineAsync(TestContext.Current.CancellationToken));
        using var output = new MemoryStream();
        await Assert.ThrowsAsync<InvalidDataException>(() =>
            SessionProtocol.WriteAsync(output, new SessionResponse { Body = Encoding.ASCII.GetString(big) }, TestContext.Current.CancellationToken));
    }
}
