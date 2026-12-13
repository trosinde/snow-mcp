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
