using System.Diagnostics;
using System.Runtime.Versioning;

namespace SnowMcp.Tests;

/// <summary>SnowMcp.Manager.exe and <c>snow-mcp.exe approval-demo</c> as processes (Windows runner, no instance, no Edge).</summary>
[SupportedOSPlatform("windows")]
public sealed class ManagerProcessTests : IDisposable
{
    private readonly TempProfile _profile = new();
    private readonly List<Process> _started = [];

    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static void NeedWindows() => Assert.SkipUnless(OperatingSystem.IsWindows(), "Needs Windows; runs in 'Build and test (Windows)'.");

    private Process StartManager()
    {
        var p = Process.Start(_profile.Command(WindowsTestSupport.ManagerExe(), ""))!;
        _started.Add(p);
        return p;
    }

    private async Task<(int Exit, string Error)> DemoAsync()
    {
        using var p = Process.Start(_profile.Command(WindowsTestSupport.ServerExe(), "approval-demo"))!;
        var error = p.StandardError.ReadToEndAsync(Ct);
        await p.WaitForExitAsync(Ct).WaitAsync(TimeSpan.FromSeconds(60), Ct);
        return (p.ExitCode, (await error).Trim());
    }

    /// <summary>The Manager listens once the demo reaches it; retry until then.</summary>
    private async Task<(int Exit, string Error)> DemoWithManagerAsync()
    {
        for (var i = 0; ; i++)
        {
            var result = await DemoAsync();
            if (result.Error != "Snow MCP Manager is not running – approval not possible." || i >= 30)
            {
                return result;
            }

            await Task.Delay(500, Ct);
        }
    }

    [Fact]
    public async Task Approval_demo_without_Manager_is_refused()
    {
        NeedWindows();
        _profile.WriteSettings(null);
        var (exit, error) = await DemoAsync();
        Assert.Equal(1, exit);
        Assert.Equal("Snow MCP Manager is not running – approval not possible.", error);
    }

    [Fact]
    public async Task Approval_demo_times_out_in_the_Manager()
    {
        NeedWindows();
        _profile.WriteSettings(null, """{ "approvalSeconds": 3 }""");
        StartManager();
        var (exit, error) = await DemoWithManagerAsync();
        Assert.Equal(1, exit);
        Assert.Equal("No answer – denied after 3 seconds.", error);
    }

    [Fact]
    public async Task Second_start_exits()
    {
        NeedWindows();
        _profile.WriteSettings(null, """{ "approvalSeconds": 3 }""");
        var first = StartManager();
        // Wait until the first one serves the pipe.
        await DemoWithManagerAsync();
        var second = StartManager();
        await second.WaitForExitAsync(Ct).WaitAsync(TimeSpan.FromSeconds(30), Ct);
        Assert.Equal(0, second.ExitCode);
        Assert.False(first.HasExited);
    }

    public void Dispose()
    {
        foreach (var p in _started)
        {
            try
            {
                if (!p.HasExited)
                {
                    p.Kill(entireProcessTree: true);
                    p.WaitForExit(10_000);
                }
            }
            catch (InvalidOperationException)
            {
            }

            p.Dispose();
        }

        _profile.Dispose();
    }
}
