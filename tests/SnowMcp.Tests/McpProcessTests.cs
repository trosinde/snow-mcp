using System.Diagnostics;
using System.Runtime.Versioning;
using System.Text.Json.Nodes;
using SnowMcp.Core.Edge;

namespace SnowMcp.Tests;

/// <summary><c>snow-mcp.exe</c> exit codes without a session (any platform).</summary>
public class ProgramTests
{
    private static async Task<(int Exit, string Error, string Output)> RunAsync(string args)
    {
        var dll = Path.Combine(AppContext.BaseDirectory, "snow-mcp.dll");
        var start = new ProcessStartInfo(Environment.GetEnvironmentVariable("DOTNET_HOST_PATH") ?? "dotnet", $"\"{dll}\" {args}")
        {
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            RedirectStandardInput = true,
        };
        using var p = Process.Start(start)!;
        var ct = TestContext.Current.CancellationToken;
        var error = p.StandardError.ReadToEndAsync(ct);
        var output = p.StandardOutput.ReadToEndAsync(ct);
        await p.WaitForExitAsync(ct).WaitAsync(TimeSpan.FromSeconds(60), ct);
        return (p.ExitCode, await error, await output);
    }

    [Fact]
    public async Task No_command_prints_usage_and_exits_2()
    {
        var (exit, error, output) = await RunAsync("");
        Assert.Equal(2, exit);
        Assert.Contains("snow-mcp.exe --stdio", error, StringComparison.Ordinal);
        Assert.Equal("", output);
    }

    [Fact]
    public async Task Approval_demo_needs_Windows()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Runs as ManagerProcessTests on Windows.");
        var (exit, error, _) = await RunAsync("approval-demo");
        Assert.Equal(3, exit);
        Assert.Equal("The session service needs Windows (Microsoft Edge, named pipe).", error.Trim());
    }

    [Fact]
    public async Task Stdio_needs_Windows()
    {
        Assert.SkipWhen(OperatingSystem.IsWindows(), "Checks the message on other platforms.");
        var (exit, error, output) = await RunAsync("--stdio");
        Assert.Equal(3, exit);
        Assert.Equal("The session service needs Windows (Microsoft Edge, named pipe).", error.Trim());
        Assert.Equal("", output);
    }
}

/// <summary>The MCP server over stdio with the real Edge against <see cref="FakeInstance"/> (Windows runner).</summary>
[SupportedOSPlatform("windows")]
[Collection(RealEdge.Name)]
public sealed class McpProcessTests : IDisposable
{
    private readonly TempProfile _profile = new();
    private readonly FakeInstance _instance = new();
    private Process? _server;

    private static string Exe()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), WindowsTestSupport.SkipReason);
        Assert.SkipWhen(EdgeLocator.System.Find() is null, "Microsoft Edge not installed.");
        return WindowsTestSupport.ServerExe();
    }

    private async Task<JsonObject> RequestAsync(int id, string method, JsonObject? parameters)
    {
        var message = new JsonObject { ["jsonrpc"] = "2.0", ["id"] = id, ["method"] = method };
        if (parameters is not null)
        {
            message["params"] = parameters;
        }

        await _server!.StandardInput.WriteLineAsync(message.ToJsonString());
        await _server.StandardInput.FlushAsync(TestContext.Current.CancellationToken);
        while (true)
        {
            var line = await _server.StandardOutput.ReadLineAsync(TestContext.Current.CancellationToken)
                .AsTask().WaitAsync(TimeSpan.FromSeconds(90), TestContext.Current.CancellationToken)
                ?? throw new InvalidOperationException("Server closed stdout.");
            // Every stdout line must be JSON-RPC.
            var node = JsonNode.Parse(line)!.AsObject();
            Assert.Equal("2.0", (string?)node["jsonrpc"]);
            if (node["id"] is { } got && (int)got == id)
            {
                return node;
            }
        }
    }

    private static JsonObject ToolResult(JsonObject response)
    {
        var result = response["result"]!;
        Assert.False((bool?)result["isError"] ?? false, result.ToJsonString());
        return JsonNode.Parse((string)result["content"]![0]!["text"]!)!.AsObject();
    }

    [Fact]
    public async Task Search_and_item_run_through_the_session_and_leave_no_Edge()
    {
        var exe = Exe();
        _profile.WriteSettings(_instance.Url, """{ "allowLoopbackHttp": true, "lastClientSeconds": 3 }""");
        _instance.Api["/api/sn_sc/servicecatalog/items"] = Fixtures.Read("items-search.json");
        _instance.Api[$"/api/sn_sc/servicecatalog/items/{Fixtures.Laptop}"] = Fixtures.Read("item-detail.json");

        // Retention (spec tool-call-log): an old day file goes at start, an unknown file stays.
        Directory.CreateDirectory(_profile.LogDirectory);
        var old = Path.Combine(_profile.LogDirectory, $"calls-{DateTime.Now.AddDays(-40):yyyyMMdd}.jsonl");
        var notes = Path.Combine(_profile.LogDirectory, "notes.txt");
        File.WriteAllText(old, "");
        File.WriteAllText(notes, "");

        var start = _profile.Command(exe, "--stdio");
        start.RedirectStandardInput = true;
        _server = Process.Start(start)!;
        var stderr = _server.StandardError.ReadToEndAsync(TestContext.Current.CancellationToken);

        var init = await RequestAsync(1, "initialize", new JsonObject
        {
            ["protocolVersion"] = "2025-06-18",
            ["capabilities"] = new JsonObject(),
            ["clientInfo"] = new JsonObject { ["name"] = "test", ["version"] = "1" },
        });
        Assert.Equal("servicenow", (string?)init["result"]!["serverInfo"]!["name"]);
        await _server.StandardInput.WriteLineAsync("""{"jsonrpc":"2.0","method":"notifications/initialized"}""");

        var list = await RequestAsync(2, "tools/list", null);
        Assert.Equal(8, list["result"]!["tools"]!.AsArray().Count);

        var search = ToolResult(await RequestAsync(3, "tools/call", new JsonObject
        {
            ["name"] = "snow_search_items",
            ["arguments"] = new JsonObject { ["query"] = "laptop & dock" },
        }));
        var hit = search["items"]!.AsArray()[0]!;
        Assert.Equal($"{_instance.Url.GetLeftPart(UriPartial.Authority)}/sp?id=sc_cat_item&sys_id={Fixtures.Laptop}", (string?)hit["url"]);
        Assert.Contains(_instance.Requests, r => r.Contains("sysparm_text=laptop%20%26%20dock", StringComparison.Ordinal));

        var item = ToolResult(await RequestAsync(4, "tools/call", new JsonObject
        {
            ["name"] = "snow_get_item",
            ["arguments"] = new JsonObject { ["sys_id"] = Fixtures.Laptop },
        }));
        Assert.Equal("Standard Laptop", (string?)item["name"]);
        Assert.True(_instance.SawToken && _instance.SawCookie);

        _server.StandardInput.Close();
        await _server.WaitForExitAsync(TestContext.Current.CancellationToken).WaitAsync(TimeSpan.FromSeconds(30), TestContext.Current.CancellationToken);
        var error = await stderr;
        Assert.DoesNotContain(_instance.Token, error, StringComparison.Ordinal);
        Assert.DoesNotContain(_instance.Cookie, error, StringComparison.Ordinal);
        foreach (var file in Directory.GetFiles(_profile.DataDirectory, "*", SearchOption.TopDirectoryOnly)
            .Concat(Directory.Exists(_profile.LogDirectory) ? Directory.GetFiles(_profile.LogDirectory) : []))
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotContain(_instance.Token, text, StringComparison.Ordinal);
            Assert.DoesNotContain(_instance.Cookie, text, StringComparison.Ordinal);
        }

        Assert.False(File.Exists(old), "Old log file not removed at start.");
        Assert.True(File.Exists(notes));
        var records = Directory.GetFiles(_profile.LogDirectory, "calls-*.jsonl").SelectMany(File.ReadAllLines)
            .Select(SnowMcp.Core.Tools.ToolCallLogReader.Parse).ToList();
        Assert.Equal(["snow_search_items", "snow_get_item"], records.Select(r => r!.Tool));
        Assert.Equal("test", records[0]!.Client);

        Assert.True(WindowsTestSupport.WaitUntil(() => WindowsTestSupport.EdgeProcessesUsing(_profile.EdgeProfile) == 0, TimeSpan.FromSeconds(60)),
            "Edge still runs after the MCP server ended.");
    }

    public void Dispose()
    {
        if (_server is { HasExited: false })
        {
            _server.Kill(true);
        }

        _server?.Dispose();
        _instance.Dispose();
        _profile.Dispose();
    }
}
