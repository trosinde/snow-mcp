using SnowMcp.Core.Session;

namespace SnowMcp.Tests;

public class RequestCheckTests
{
    [Theory]
    [InlineData("GET", "/api/now/ui/user/current_user")]
    [InlineData("POST", "/api/sn_sc/servicecatalog/items/abc/order_now")]
    [InlineData("GET", "/api/now/table/sc_request?sysparm_query=active=true^opened_by=x&sysparm_limit=5")]
    public void Allowed(string method, string path) => Assert.True(RequestCheck.IsAllowed(method, path));

    [Theory]
    [InlineData("DELETE", "/api/now/table/sc_request/1")]
    [InlineData("PUT", "/api/now/table/sc_request/1")]
    [InlineData("get", "/api/now/table/sc_request")]
    [InlineData("GET", "https://other.example.local/api/now/table/sys_user")]
    [InlineData("GET", "//other.example.local/api/now")]
    [InlineData("GET", "/sp")]
    [InlineData("GET", "/api/../login.do")]
    [InlineData("GET", "/api/now/%2e%2e/x")]
    [InlineData("GET", "/api//x")]
    [InlineData("GET", "/api/x y")]
    [InlineData("GET", "/api/x\nHost: a")]
    [InlineData("GET", "")]
    [InlineData(null, "/api/x")]
    public void Refused(string? method, string path) => Assert.False(RequestCheck.IsAllowed(method, path));

    [Fact]
    public async Task Refused_call_sends_nothing_and_names_the_rule()
    {
        var edge = new FakeEdgeHost();
        using var timers = new LifecycleTimers(new ManualTimeProvider(), () => SessionTiming.Default, () => { }, () => { });
        var handler = new SessionHandler(edge, () => FakeEdgeHost.Settings, timers, new ListLog());
        var r = await handler.HandleAsync(
            new SessionRequest { Id = 1, Op = SessionOps.Call, Method = "GET", Path = "https://other.example.local/api/now/table/sys_user" },
            TestContext.Current.CancellationToken);
        Assert.False(r.Ok);
        Assert.Equal("Only GET and POST below /api/ on the configured instance are allowed.", r.Error);
        Assert.Equal(0, edge.Page.Calls);
        Assert.Equal(0, edge.Starts);
    }
}
