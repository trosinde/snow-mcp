using SnowMcp.Core.Session;

namespace SnowMcp.Tests;

public class LifecycleTimerTests
{
    private sealed class Probe
    {
        public int Idle;
        public int Gone;
    }

    private static (ManualTimeProvider Time, LifecycleTimers Timers, Probe Probe) Create()
    {
        var time = new ManualTimeProvider();
        var probe = new Probe();
        var timers = new LifecycleTimers(time, () => SessionTiming.Default, () => probe.Idle++, () => probe.Gone++);
        return (time, timers, probe);
    }

    [Fact]
    public void Edge_closes_10_minutes_after_the_last_call()
    {
        var (time, timers, probe) = Create();
        using (timers)
        {
            timers.ClientConnected();
            timers.CallStarted();
            time.Advance(TimeSpan.FromMinutes(30));
            Assert.Equal(0, probe.Idle);
            timers.CallFinished();
            time.Advance(TimeSpan.FromMinutes(9));
            timers.CallStarted();
            timers.CallFinished();
            time.Advance(TimeSpan.FromMinutes(9.9));
            Assert.Equal(0, probe.Idle);
            time.Advance(TimeSpan.FromMinutes(0.2));
            Assert.Equal(1, probe.Idle);
        }
    }

    [Fact]
    public void Service_ends_30_seconds_after_the_last_client()
    {
        var (time, timers, probe) = Create();
        using (timers)
        {
            timers.ClientConnected();
            timers.ClientConnected();
            timers.ClientDisconnected();
            time.Advance(TimeSpan.FromMinutes(5));
            Assert.Equal(0, probe.Gone);
            timers.ClientDisconnected();
            time.Advance(TimeSpan.FromSeconds(29));
            timers.ClientConnected();
            time.Advance(TimeSpan.FromMinutes(5));
            Assert.Equal(0, probe.Gone);
            timers.ClientDisconnected();
            time.Advance(TimeSpan.FromSeconds(30));
            Assert.Equal(1, probe.Gone);
        }
    }

    [Fact]
    public void Service_without_any_client_ends_after_30_seconds()
    {
        var (time, timers, probe) = Create();
        using (timers)
        {
            time.Advance(TimeSpan.FromSeconds(30));
            Assert.Equal(1, probe.Gone);
        }
    }

    [Fact]
    public async Task Stop_Edge_cancels_the_idle_close()
    {
        var (time, timers, probe) = Create();
        using (timers)
        {
            var edge = new FakeEdgeHost();
            var handler = new SessionHandler(edge, () => FakeEdgeHost.Settings, timers, new ListLog());
            await handler.HandleAsync(new SessionRequest { Op = SessionOps.Call, Method = "GET", Path = "/api/x" }, TestContext.Current.CancellationToken);
            var r = await handler.HandleAsync(new SessionRequest { Op = SessionOps.StopEdge }, TestContext.Current.CancellationToken);
            Assert.Equal("Idle", r.State);
            time.Advance(TimeSpan.FromMinutes(11));
            Assert.Equal(0, probe.Idle);
            var status = await handler.HandleAsync(new SessionRequest { Op = SessionOps.Status }, TestContext.Current.CancellationToken);
            Assert.Equal(("Idle", "snow.example.local"), (status.State, status.Host));
        }
    }
}
