using System.Runtime.Versioning;
using SnowMcp.Core.Edge;
using SnowMcp.Core.Session;

namespace SnowMcp.Tests;

/// <summary>Session handler with the real Edge against <see cref="FakeInstance"/> (Windows runner).</summary>
[SupportedOSPlatform("windows")]
[Collection(RealEdge.Name)]
public sealed class EdgeSessionTests : IAsyncDisposable
{
    private readonly TempProfile _profile = new();
    private readonly FakeInstance _instance = new();
    private EdgeHost? _edge;
    private LifecycleTimers? _timers;

    private SessionHandler Create(SessionTiming? timing = null)
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), WindowsTestSupport.SkipReason);
        Assert.SkipWhen(EdgeLocator.System.Find() is null, "Microsoft Edge not installed.");
        var settings = new SnowSettings(_instance.Url, "sp", timing ?? SessionTiming.Default);
        _edge = new EdgeHost(_profile.EdgeProfile, EdgeLocator.System, TimeProvider.System);
        var edge = _edge;
        _timers = new LifecycleTimers(TimeProvider.System, () => settings.Timing, () => _ = edge.StopAsync(), () => { });
        _timers.ClientConnected();
        return new SessionHandler(_edge, () => settings, _timers, new FileSessionLog(_profile.LogDirectory, TimeProvider.System));
    }

    private static Task<SessionResponse> CurrentUser(SessionHandler handler) =>
        handler.HandleAsync(new SessionRequest { Id = 1, Op = SessionOps.Call, Method = "GET", Path = "/api/now/ui/user/current_user" }, TestContext.Current.CancellationToken);

    [Fact]
    public async Task Call_runs_inside_Edge_with_cookie_and_token_and_values_never_leave_it()
    {
        var handler = Create();
        var r = await CurrentUser(handler);

        Assert.True(r.Ok, r.Error);
        Assert.Equal(200, r.Status);
        Assert.StartsWith("application/json", r.ContentType, StringComparison.Ordinal);
        Assert.True(_instance.SawToken && _instance.SawCookie);

        // Spec "Session values never leave Edge": pipe message and log hold neither value.
        var pipeMessage = SessionProtocol.Serialize(r);
        var log = string.Concat(Directory.GetFiles(_profile.LogDirectory).Select(File.ReadAllText));
        foreach (var secret in new[] { _instance.Token, _instance.Cookie })
        {
            Assert.DoesNotContain(secret, pipeMessage, StringComparison.Ordinal);
            Assert.DoesNotContain(secret, log, StringComparison.Ordinal);
        }

        Assert.Contains("call GET /api/now/ui/user/current_user 200", log, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Refused_call_sends_nothing()
    {
        var handler = Create();
        Assert.Equal(200, (await CurrentUser(handler)).Status);
        var before = _instance.ApiCalls;
        var r = await handler.HandleAsync(new SessionRequest { Op = SessionOps.Call, Method = "DELETE", Path = "/api/now/ui/user/current_user" }, TestContext.Current.CancellationToken);
        Assert.Equal(SessionErrors.RefusedRequest, r.Error);
        Assert.Equal(before, _instance.ApiCalls);
    }

    [Fact]
    public async Task Expired_session_is_renewed_once()
    {
        var handler = Create();
        Assert.Equal(200, (await CurrentUser(handler)).Status);
        var (calls, loads) = (_instance.ApiCalls, _instance.PageLoads);

        _instance.UnauthorizedTimes(1);
        var r = await CurrentUser(handler);

        Assert.Equal(200, r.Status);
        // The rejected call, the sign-in check after the reload, and the repeated call.
        Assert.Equal(calls + 3, _instance.ApiCalls);
        Assert.Equal(loads + 1, _instance.PageLoads);
    }

    [Fact]
    public async Task Token_the_instance_rejects_is_not_a_sign_in()
    {
        var handler = Create(SessionTiming.Default with { SilentSignIn = TimeSpan.FromSeconds(1), SignInTimeout = TimeSpan.FromSeconds(3) });
        Assert.Equal(200, (await CurrentUser(handler)).Status);
        _instance.AlwaysUnauthorized = true;

        var r = await CurrentUser(handler);

        Assert.Equal("Sign-in to 127.0.0.1 did not finish within 2 minutes.", r.Error);
        Assert.Equal(EdgeState.Idle, _edge!.State);
    }

    [Fact]
    public async Task Confirmation_shows_the_window_and_the_call_succeeds()
    {
        _instance.RequireConfirmation = true;
        var handler = Create(SessionTiming.Default with { SilentSignIn = TimeSpan.FromSeconds(2), SignInTimeout = TimeSpan.FromSeconds(60) });
        var call = CurrentUser(handler);
        Assert.True(WindowsTestSupport.WaitUntil(() => _edge!.State == EdgeState.SigningIn, TimeSpan.FromSeconds(40)), "window shown for the confirmation");

        _instance.Confirmed = true;
        var r = await call;

        Assert.Equal(200, r.Status);
        Assert.Equal(EdgeState.Running, _edge!.State);
    }

    [Fact]
    public async Task Confirmation_not_given_fails_and_closes_Edge()
    {
        _instance.RequireConfirmation = true;
        var handler = Create(SessionTiming.Default with { SilentSignIn = TimeSpan.FromSeconds(1), SignInTimeout = TimeSpan.FromSeconds(3) });

        var r = await CurrentUser(handler);

        Assert.Equal("Sign-in to 127.0.0.1 did not finish within 2 minutes.", r.Error);
        Assert.Equal(EdgeState.Idle, _edge!.State);
        Assert.True(WindowsTestSupport.WaitUntil(() => WindowsTestSupport.EdgeProcessesUsing(_profile.EdgeProfile) == 0, TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public async Task Stop_Edge_closes_it_and_the_next_call_starts_it_again()
    {
        var handler = Create();
        Assert.Equal(200, (await CurrentUser(handler)).Status);
        Assert.True(WindowsTestSupport.EdgeProcessesUsing(_profile.EdgeProfile) > 0);

        var stop = await handler.HandleAsync(new SessionRequest { Op = SessionOps.StopEdge }, TestContext.Current.CancellationToken);

        Assert.Equal("Idle", stop.State);
        Assert.True(WindowsTestSupport.WaitUntil(() => WindowsTestSupport.EdgeProcessesUsing(_profile.EdgeProfile) == 0, TimeSpan.FromSeconds(5)));
        Assert.Equal(200, (await CurrentUser(handler)).Status);
        Assert.Equal(EdgeState.Running, _edge!.State);
    }

    [Fact]
    public async Task Idle_Edge_is_closed()
    {
        var handler = Create(SessionTiming.Default with { Idle = TimeSpan.FromSeconds(2) });
        Assert.Equal(200, (await CurrentUser(handler)).Status);

        Assert.True(WindowsTestSupport.WaitUntil(() => _edge!.State == EdgeState.Idle, TimeSpan.FromSeconds(15)));
        Assert.True(WindowsTestSupport.WaitUntil(() => WindowsTestSupport.EdgeProcessesUsing(_profile.EdgeProfile) == 0, TimeSpan.FromSeconds(5)));
        var status = await handler.HandleAsync(new SessionRequest { Op = SessionOps.Status }, TestContext.Current.CancellationToken);
        Assert.Equal(("Idle", 1, "127.0.0.1"), (status.State, status.Clients, status.Host));
    }

    public async ValueTask DisposeAsync()
    {
        _timers?.Dispose();
        if (_edge is not null)
        {
            await _edge.DisposeAsync();
        }

        _instance.Dispose();
        _profile.Dispose();
    }
}

[CollectionDefinition(Name, DisableParallelization = true)]
public sealed class RealEdge
{
    public const string Name = "Real Edge";
}
