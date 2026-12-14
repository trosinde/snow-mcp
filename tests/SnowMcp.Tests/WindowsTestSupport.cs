using System.Diagnostics;
using System.Runtime.Versioning;
using SnowMcp.Core.Edge;

namespace SnowMcp.Tests;

/// <summary>Helpers for the Windows-only tests (real Edge, Job Object, session service process).</summary>
[SupportedOSPlatform("windows")]
internal static class WindowsTestSupport
{
    public const string SkipReason = "Needs Windows and Microsoft Edge; runs in 'Build and test (Windows)'.";

    /// <summary><c>msedge.exe</c> processes whose command line uses <paramref name="profile"/>.</summary>
    public static int EdgeProcessesUsing(string profile)
    {
        var count = 0;
        foreach (var p in Process.GetProcessesByName("msedge"))
        {
            using (p)
            {
                if (OrphanCleaner.ReadCommandLine(p.Id) is { } cl && EdgeArguments.SameProfile(EdgeArguments.ProfileOf(cl), profile))
                {
                    count++;
                }
            }
        }

        return count;
    }

    public static bool WaitUntil(Func<bool> condition, TimeSpan timeout)
    {
        var sw = Stopwatch.StartNew();
        while (sw.Elapsed < timeout)
        {
            if (condition())
            {
                return true;
            }

            Thread.Sleep(200);
        }

        return condition();
    }

    /// <summary>snow-mcp.exe of the same build configuration as the tests.</summary>
    public static string ServerExe()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        var configuration = dir.Parent!.Name; // bin/<configuration>/net10.0
        var root = dir;
        while (root is not null && !File.Exists(Path.Combine(root.FullName, "SnowMcp.slnx")))
        {
            root = root.Parent;
        }

        var exe = Path.Combine(root!.FullName, "src", "SnowMcp.Server", "bin", configuration, "net10.0", "snow-mcp.exe");
        return File.Exists(exe) ? exe : throw new FileNotFoundException("Build SnowMcp.Server first.", exe);
    }

    /// <summary>SnowMcp.Manager.exe of the same build configuration as the tests.</summary>
    public static string ManagerExe()
    {
        var server = new FileInfo(ServerExe());
        var src = server.Directory!.Parent!.Parent!.Parent!.Parent!.FullName; // src/SnowMcp.Server/bin/<cfg>/net10.0
        var configuration = server.Directory.Parent!.Name;
        var exe = Path.Combine(src, "SnowMcp.Manager", "bin", configuration, "net10.0-windows", "SnowMcp.Manager.exe");
        return File.Exists(exe) ? exe : throw new FileNotFoundException("Build SnowMcp.Manager first.", exe);
    }
}

/// <summary>Temp data folder and settings for one test, removed afterwards.</summary>
internal sealed class TempProfile : IDisposable
{
    public TempProfile()
    {
        Root = Directory.CreateTempSubdirectory("snowmcp-test-").FullName;
        Suffix = "." + Guid.NewGuid().ToString("N")[..8];
    }

    public string Root { get; }

    public string Suffix { get; }

    public string DataDirectory => Path.Combine(Root, "data");

    public string EdgeProfile => Path.Combine(DataDirectory, "EdgeProfile");

    public string SettingsFile => Path.Combine(Root, "settings.json");

    public string LogDirectory => Path.Combine(DataDirectory, "logs");

    public void WriteSettings(Uri? instance, string testing = """{ "allowLoopbackHttp": true }""") =>
        File.WriteAllText(SettingsFile, instance is null
            ? $$"""{ "testing": {{testing}} }"""
            : $$"""{ "instanceUrl": "{{instance.GetLeftPart(UriPartial.Authority)}}", "testing": {{testing}} }""");

    public ProcessStartInfo Command(string exe, string args)
    {
        var start = new ProcessStartInfo(exe, args)
        {
            UseShellExecute = false,
            RedirectStandardError = true,
            RedirectStandardOutput = true,
        };
        start.Environment["SNOWMCP_DATA"] = DataDirectory;
        start.Environment["SNOWMCP_SETTINGS"] = SettingsFile;
        start.Environment["SNOWMCP_INSTANCE"] = Suffix;
        return start;
    }

    public void Dispose()
    {
        for (var i = 0; i < 10; i++)
        {
            try
            {
                Directory.Delete(Root, true);
                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                Thread.Sleep(500); // Edge may still release files
            }
        }
    }
}
