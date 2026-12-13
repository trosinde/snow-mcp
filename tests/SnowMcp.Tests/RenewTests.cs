using SnowMcp.Core.Session;

namespace SnowMcp.Tests;

public class RenewTests
{
    private static async Task<(SessionResponse Response, FakeEdgeHost Edge)> Call(params Func<PageResponse>[] answers)
    {
        var edge = new FakeEdgeHost();
        foreach (var a in answers)
        {
            edge.Page.Answers.Enqueue(a);
        }

        using var timers = new LifecycleTimers(new ManualTimeProvider(), () => SessionTiming.Default, () => { }, () => { });
        var handler = new SessionHandler(edge, () => FakeEdgeHost.Settings, timers, new ListLog());
        var r = await handler.HandleAsync(new SessionRequest { Id = 1, Op = SessionOps.Call, Method = "GET", Path = "/api/now/ui/user/current_user" }, TestContext.Current.CancellationToken);
        return (r, edge);
    }

    [Fact]
    public async Task Ok_answer_is_returned_without_reload()
    {
        var (r, edge) = await Call();
        Assert.Equal(200, r.Status);
        Assert.Equal((1, 0), (edge.Page.Calls, edge.Page.Reloads));
    }

    [Theory]
    [InlineData(401, "application/json")]
    [InlineData(0, "")]
    [InlineData(302, "")]
    [InlineData(200, "text/html; charset=utf-8")]
    public async Task Expired_session_is_renewed_once(int status, string contentType)
    {
        var (r, edge) = await Call(() => new PageResponse(status, contentType, ""));
        Assert.Equal(200, r.Status);
        Assert.Equal((2, 1), (edge.Page.Calls, edge.Page.Reloads));
    }

    [Fact]
    public async Task Second_401_is_returned_and_not_repeated()
    {
        var unauthorized = () => new PageResponse(401, "application/json", """{"error":{}}""");
        var (r, edge) = await Call(unauthorized, unauthorized, unauthorized);
        Assert.True(r.Ok);
        Assert.Equal(401, r.Status);
        Assert.Equal((2, 1), (edge.Page.Calls, edge.Page.Reloads));
    }

    [Fact]
    public async Task Page_gone_counts_as_expired()
    {
        var (r, edge) = await Call(() => throw new PageGoneException("Execution context was destroyed."));
        Assert.Equal(200, r.Status);
        Assert.Equal(1, edge.Page.Reloads);
    }

    [Fact]
    public async Task No_instance_fails_without_starting_Edge()
    {
        var edge = new FakeEdgeHost();
        using var timers = new LifecycleTimers(new ManualTimeProvider(), () => SessionTiming.Default, () => { }, () => { });
        var handler = new SessionHandler(edge, () => SnowSettings.Empty, timers, new ListLog());
        var r = await handler.HandleAsync(new SessionRequest { Id = 1, Op = SessionOps.Call, Method = "GET", Path = "/api/x" }, TestContext.Current.CancellationToken);
        Assert.Equal(@"No ServiceNow instance configured. Set instanceUrl in %APPDATA%\SnowMcp\settings.json.", r.Error);
        Assert.Equal(0, edge.Starts);
    }
}
