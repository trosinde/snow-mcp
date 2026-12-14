using System.Diagnostics;
using System.Runtime.Versioning;
using SnowMcp.Core;
using SnowMcp.Core.Edge;
using SnowMcp.Core.Session;

namespace SnowMcp.Tests;

/// <summary><c>snow-mcp.exe service</c> and <c>check</c> as real processes (Windows runner).</summary>
[SupportedOSPlatform("windows")]
[Collection(RealEdge.Name)]
public sealed class ServiceProcessTests : IDisposable
{
    private readonly TempProfile _profile = new();
    private readonly FakeInstance _instance = new();
    private readonly List<Process> _processes = [];

    private static string Exe()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), WindowsTestSupport.SkipReason);
        Assert.SkipWhen(EdgeLocator.System.Find() is null, "Microsoft Edge not installed.");
        return WindowsTestSupport.ServerExe();
    }

    private Process Start(string args)
    {
        var p = Process.Start(_profile.Command(Exe(), args))!;
        _processes.Add(p);
        return p;
    }

    private async Task<(int Exit, string Error)> RunCheckAsync()
    {
        var p = Start("check");
        var error = p.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);
        var output = p.StandardOutput.ReadToEndAsync(TestContext.Current.CancellationToken);
        await p.WaitForExitAsync(TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(90), TestContext.Current.CancellationToken);
        Assert.Equal("", await output); // stdout stays free for MCP
        var text = (await error).Trim();
        if (text.StartsWith("Snow MCP session service did not answer", StringComparison.Ordinal) && Directory.Exists(_profile.LogDirectory))
        {
            // Diagnostics for CI: the service has no console, its log says why it did not answer.
            text += Environment.NewLine + string.Concat(Directory.GetFiles(_profile.LogDirectory).Select(File.ReadAllText));
        }

        return (p.ExitCode, text);
    }

    /// <summary>Service processes of this test: snow-mcp.exe whose environment we cannot read, so by start time.</summary>
    private static int[] ServicePids() => Process.GetProcessesByName("snow-mcp").Select(p => { using (p) { return p.Id; } }).ToArray();

    [Fact]
    public async Task Check_starts_the_service_and_reports_the_connection()
    {
        Exe();
        _profile.WriteSettings(_instance.Url, """{ "allowLoopbackHttp": true, "lastClientSeconds": 3 }""");

        var (exit, error) = await RunCheckAsync();

        Assert.Equal("Connected to 127.0.0.1.", error);
        Assert.Equal(0, exit);
        Assert.DoesNotContain("max.muster", error, StringComparison.OrdinalIgnoreCase);
        // Spec "Service ends with its last client": Edge closed and service gone after 3 s without a client.
        Assert.True(WindowsTestSupport.WaitUntil(() => WindowsTestSupport.EdgeProcessesUsing(_profile.EdgeProfile) == 0, TimeSpan.FromSeconds(20)));
    }

    [Fact]
    public async Task Check_without_instance_names_the_setting()
    {
        Exe();
        _profile.WriteSettings(null, """{ "lastClientSeconds": 2 }""");

        var (exit, error) = await RunCheckAsync();

        Assert.Equal(@"No ServiceNow instance configured. Set instanceUrl in %APPDATA%\SnowMcp\settings.json.", error);
        Assert.Equal(1, exit);
        Assert.Equal(0, WindowsTestSupport.EdgeProcessesUsing(_profile.EdgeProfile));
    }

    [Fact]
    public async Task Second_service_start_exits_at_once()
    {
        Exe();
        _profile.WriteSettings(_instance.Url, """{ "allowLoopbackHttp": true, "lastClientSeconds": 30 }""");
        var first = Start("service");
        await Task.Delay(1000, TestContext.Current.CancellationToken);
        Assert.False(first.HasExited);

        var second = Start("service");

        Assert.True(second.WaitForExit(5000));
        Assert.Equal(0, second.ExitCode);
        Assert.False(first.HasExited);
    }

    [Fact]
    public async Task Killed_service_leaves_no_Edge()
    {
        Exe();
        _profile.WriteSettings(_instance.Url, """{ "allowLoopbackHttp": true, "lastClientSeconds": 60 }""");
        var before = ServicePids();
        var (exit, _) = await RunCheckAsync();
        Assert.Equal(0, exit);
        Assert.True(WindowsTestSupport.EdgeProcessesUsing(_profile.EdgeProfile) > 0, "Edge still runs for 60 s after the check");
        var service = ServicePids().Except(before).Single();

        using (var kill = Process.Start(new ProcessStartInfo("taskkill", $"/F /PID {service}") { UseShellExecute = false, CreateNoWindow = true })!)
        {
            await kill.WaitForExitAsync(TestContext.Current.CancellationToken);
        }

        Assert.True(WindowsTestSupport.WaitUntil(() => WindowsTestSupport.EdgeProcessesUsing(_profile.EdgeProfile) == 0, TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public async Task Orphaned_Edge_is_ended_when_the_service_starts()
    {
        Exe();
        var edge = EdgeLocator.System.Find()!;
        _profile.WriteSettings(_instance.Url, """{ "allowLoopbackHttp": true, "lastClientSeconds": 3 }""");
        Directory.CreateDirectory(_profile.EdgeProfile);
        using var orphan = Process.Start(new ProcessStartInfo(edge, $"--headless=new \"--user-data-dir={_profile.EdgeProfile}\" --no-first-run about:blank") { UseShellExecute = false })!;
        Assert.True(WindowsTestSupport.WaitUntil(() => WindowsTestSupport.EdgeProcessesUsing(_profile.EdgeProfile) > 0, TimeSpan.FromSeconds(20)));

        var (exit, error) = await RunCheckAsync();

        Assert.Equal((0, "Connected to 127.0.0.1."), (exit, error));
        Assert.True(orphan.HasExited || orphan.WaitForExit(5000), "the orphan was ended");
    }

    /// <summary>A client of the running service of this test; it must already run (no start).</summary>
    private async Task<SessionClient> ClientAsync()
    {
        var paths = new AppPaths(_profile.DataDirectory, _profile.SettingsFile, _profile.Suffix);
        return await SessionClient.ConnectAsync(new NamedPipeConnector(UserPipes.SessionPipe(paths)),
            new SessionClientTests.Starter(new InvalidOperationException("The service should already run.")), TimeProvider.System,
            TestContext.Current.CancellationToken);
    }

    private static SessionRequest CurrentUser => new() { Op = SessionOps.Call, Method = "GET", Path = SessionPaths.CurrentUser };

    [Fact]
    public async Task Forget_removes_profile_and_leaves_no_Edge()
    {
        Exe();
        var ct = TestContext.Current.CancellationToken;
        _profile.WriteSettings(_instance.Url, """{ "allowLoopbackHttp": true, "lastClientSeconds": 60 }""");
        var settings = File.ReadAllText(_profile.SettingsFile);
        Assert.Equal(0, (await RunCheckAsync()).Exit);
        Assert.True(WindowsTestSupport.EdgeProcessesUsing(_profile.EdgeProfile) > 0, "Edge runs after the check");
        Assert.True(Directory.Exists(_profile.EdgeProfile));

        await using var client = await ClientAsync();
        var forget = await client.SendAsync(new SessionRequest { Op = SessionOps.ForgetSession }, ct);

        Assert.True(forget.Ok, forget.Error);
        Assert.Equal(0, WindowsTestSupport.EdgeProcessesUsing(_profile.EdgeProfile));
        Assert.False(Directory.Exists(_profile.EdgeProfile));
        Assert.Equal(nameof(EdgeState.Idle), (await client.SendAsync(new SessionRequest { Op = SessionOps.Status }, ct)).State);
        // Other folders untouched.
        Assert.Equal(settings, File.ReadAllText(_profile.SettingsFile));
        Assert.True(Directory.Exists(_profile.LogDirectory));

        var call = await client.SendAsync(CurrentUser, ct);
        Assert.True(call.Ok, call.Error);
        Assert.Equal(200, call.Status);
        Assert.True(Directory.Exists(_profile.EdgeProfile));
    }

    [Fact]
    public async Task Call_during_forget_waits()
    {
        Exe();
        var ct = TestContext.Current.CancellationToken;
        _profile.WriteSettings(_instance.Url, """{ "allowLoopbackHttp": true, "lastClientSeconds": 60 }""");
        Assert.Equal(0, (await RunCheckAsync()).Exit);
        await using var first = await ClientAsync();
        await using var second = await ClientAsync();

        var forget = first.SendAsync(new SessionRequest { Op = SessionOps.ForgetSession }, ct);
        await Task.Delay(50, ct);
        var call = second.SendAsync(CurrentUser, ct);

        var (f, c) = (await forget, await call);
        Assert.True(f.Ok, f.Error);
        Assert.True(c.Ok, c.Error);
        Assert.Equal(200, c.Status);
        Assert.True(Directory.Exists(_profile.EdgeProfile), "the call started a new Edge after the forget");
        Assert.True(WindowsTestSupport.EdgeProcessesUsing(_profile.EdgeProfile) > 0);
    }

    public void Dispose()
    {
        foreach (var p in _processes)
        {
            try
            {
                if (!p.HasExited)
                {
                    p.Kill(entireProcessTree: true);
                }
            }
            catch (InvalidOperationException)
            {
            }

            p.Dispose();
        }

        if (OperatingSystem.IsWindows())
        {
            OrphanCleaner.KillEdgeUsing(_profile.EdgeProfile);
        }

        _instance.Dispose();
        _profile.Dispose();
    }
}
