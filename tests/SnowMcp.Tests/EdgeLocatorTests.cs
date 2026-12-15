using SnowMcp.Core.Edge;

namespace SnowMcp.Tests;

public class EdgeLocatorTests
{
    private const string Hklm = @"C:\Program Files (x86)\Microsoft\Edge\Application\msedge.exe";

    [Fact]
    public void App_path_of_the_user_wins()
    {
        var locator = new EdgeLocator(h => h == "HKEY_CURRENT_USER" ? @"""C:\Users\max\Edge\msedge.exe""" : Hklm, _ => true, _ => null);
        Assert.Equal(@"C:\Users\max\Edge\msedge.exe", locator.Find());
    }

    [Fact]
    public void Program_files_when_no_app_path()
    {
        var expected = Path.Combine(@"C:\Program Files (x86)", "Microsoft", "Edge", "Application", "msedge.exe");
        var locator = new EdgeLocator(_ => null, p => p == expected, v => v == "ProgramFiles(x86)" ? @"C:\Program Files (x86)" : null);
        Assert.Equal(expected, locator.Find());
    }

    [Fact]
    public void Not_installed_returns_null() => Assert.Null(new EdgeLocator(_ => Hklm, _ => false, _ => @"C:\x").Find());

    [Theory]
    [InlineData(@"""C:\e\msedge.exe"" ""--user-data-dir=C:\Users\Max Muster\AppData\Local\SnowMcpData\EdgeProfile"" --no-first-run", @"C:\Users\Max Muster\AppData\Local\SnowMcpData\EdgeProfile")]
    [InlineData(@"msedge.exe --user-data-dir=""C:\a b\P"" --x", @"C:\a b\P")]
    [InlineData(@"msedge.exe --type=renderer --user-data-dir=C:\p --x", @"C:\p")]
    [InlineData(@"msedge.exe --no-first-run", null)]
    public void Profile_is_read_from_the_command_line(string commandLine, string? profile) =>
        Assert.Equal(profile, EdgeArguments.ProfileOf(commandLine));

    [Fact]
    public void Built_arguments_round_trip_the_profile()
    {
        var profile = Path.Combine(Path.GetTempPath(), "Max Muster", "EdgeProfile");
        var args = EdgeArguments.Build(profile, new Uri("https://snow.example.local/sp"));
        Assert.True(EdgeArguments.SameProfile(EdgeArguments.ProfileOf("msedge.exe " + args), profile));
        Assert.False(EdgeArguments.SameProfile(EdgeArguments.ProfileOf("msedge.exe " + args), profile + "2"));
        Assert.Contains("--remote-debugging-port=0", args, StringComparison.Ordinal);
        Assert.EndsWith("https://snow.example.local/sp", args, StringComparison.Ordinal);
    }

    [Fact]
    public void Call_script_keeps_arguments_as_data_and_returns_no_token()
    {
        var script = EdgeHost_CallScript("POST", "/api/x');alert(1);//", """{"a":"</script>"}""");
        Assert.Contains("""fetch("/api/x\u0027);alert(1);//",""", script, StringComparison.Ordinal);
        Assert.Contains("'X-UserToken': String(window.g_ck || '')", script, StringComparison.Ordinal);
        Assert.Single(System.Text.RegularExpressions.Regex.Matches(script, "g_ck"));
        Assert.Contains("return { status:", script, StringComparison.Ordinal);
    }

    private static string EdgeHost_CallScript(string m, string p, string? b) =>
        OperatingSystem.IsWindows() ? CallScriptWindows(m, p, b) : CallScriptViaReflection(m, p, b);

    [System.Runtime.Versioning.SupportedOSPlatform("windows")]
    private static string CallScriptWindows(string m, string p, string? b) => EdgeHost.CallScript(m, p, b);

    // EdgeHost is marked Windows-only; the script itself is platform-free text.
    private static string CallScriptViaReflection(string m, string p, string? b) =>
        (string)typeof(EdgeHost).GetMethod("CallScript", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!
            .Invoke(null, [m, p, b])!;

    [Fact]
    public void Edge_environment_drops_compat_layer_and_parent_Edge_variables()
    {
        var variables = new System.Collections.Hashtable
        {
            ["PATH"] = "C:\\bin", ["__COMPAT_LAYER"] = "Detected", ["EDGE_BROWSER_PID"] = "1", ["EDGE_USER_DATA_DIR"] = "x", ["CHROME_X"] = "y", ["Temp"] = "t",
        };

        var block = (string)typeof(EdgeHost).Assembly.GetType("SnowMcp.Core.Edge.EdgeProcess")!
            .GetMethod("EnvironmentBlock", System.Reflection.BindingFlags.NonPublic | System.Reflection.BindingFlags.Static)!
            .Invoke(null, [variables])!;

        Assert.Equal("PATH=C:\\bin\0Temp=t\0\0", block);
    }
}
