using System.Diagnostics;
using System.Runtime.Versioning;
using SnowMcp.Core.Edge;

namespace SnowMcp.Tests;

[SupportedOSPlatform("windows")]
public class JobObjectTests
{
    [Fact]
    public void Processes_of_a_closed_job_are_ended()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), WindowsTestSupport.SkipReason);
        var cmd = Path.Combine(Environment.SystemDirectory, "cmd.exe");
        var job = EdgeProcess.Start(cmd, "/c ping -n 600 127.0.0.1 >nul");
        var pid = job.ProcessId;
        Assert.True(WindowsTestSupport.WaitUntil(() => job.ActiveProcesses >= 2, TimeSpan.FromSeconds(5)), "cmd and ping run in the job");
        Assert.False(job.HasExited);

        job.Dispose();

        Assert.True(WindowsTestSupport.WaitUntil(() => !IsRunning(pid), TimeSpan.FromSeconds(5)));
    }

    private static bool IsRunning(int pid)
    {
        try
        {
            using var p = Process.GetProcessById(pid);
            return !p.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
    }
}

[SupportedOSPlatform("windows")]
public class OrphanCleanerTests
{
    [Fact]
    public void Only_Edge_with_the_service_profile_is_ended()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), WindowsTestSupport.SkipReason);
        var edge = EdgeLocator.System.Find();
        Assert.SkipWhen(edge is null, "Microsoft Edge not installed.");
        using var ours = new TempProfile();
        using var other = new TempProfile();
        var started = new List<Process>();
        try
        {
            foreach (var profile in new[] { ours.EdgeProfile, other.EdgeProfile })
            {
                started.Add(Process.Start(new ProcessStartInfo(edge, $"--headless=new \"--user-data-dir={profile}\" --no-first-run about:blank") { UseShellExecute = false })!);
            }

            Assert.True(WindowsTestSupport.WaitUntil(() => WindowsTestSupport.EdgeProcessesUsing(ours.EdgeProfile) > 0 && WindowsTestSupport.EdgeProcessesUsing(other.EdgeProfile) > 0, TimeSpan.FromSeconds(20)));

            Assert.True(OrphanCleaner.KillEdgeUsing(ours.EdgeProfile) > 0);

            Assert.True(WindowsTestSupport.WaitUntil(() => WindowsTestSupport.EdgeProcessesUsing(ours.EdgeProfile) == 0, TimeSpan.FromSeconds(5)));
            Assert.True(WindowsTestSupport.EdgeProcessesUsing(other.EdgeProfile) > 0, "Edge with another profile keeps running");
        }
        finally
        {
            OrphanCleaner.KillEdgeUsing(other.EdgeProfile);
            OrphanCleaner.KillEdgeUsing(ours.EdgeProfile);
            foreach (var p in started)
            {
                p.Dispose();
            }
        }
    }
}
