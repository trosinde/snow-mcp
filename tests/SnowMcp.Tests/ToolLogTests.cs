using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using SnowMcp.Core.Permissions;
using SnowMcp.Core.Tools;

namespace SnowMcp.Tests;

/// <summary>Spec tool-call-log: one JSON line per call, result values, nothing private, several writers.</summary>
public sealed class ToolLogTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "snowmcp-log-" + Guid.NewGuid().ToString("N"));
    private readonly ManualTimeProvider _time = new();

    private string DayFile => Path.Combine(_dir, "calls-20261213.jsonl");

    private static ToolCallRecord Record(int n = 0, string? error = null) => new()
    {
        Time = new DateTime(2026, 12, 13, 8, 0, 0, DateTimeKind.Utc).AddSeconds(n),
        Tool = "snow_get_item",
        Client = "Claude Code",
        Result = error is null ? ToolResult.Ok : ToolResult.Error,
        Error = error,
        Results = 1,
        Ms = 300,
        SysId = Fixtures.Laptop,
    };

    [Fact]
    public void One_json_line_per_call()
    {
        new FileToolLog(_dir).Write(Record() with { Tool = "snow_search_items", SysId = null, Results = 2 });
        var line = Assert.Single(File.ReadAllLines(DayFile));
        Assert.Equal(
            """{"time":"2026-12-13T08:00:00Z","tool":"snow_search_items","client":"Claude Code","result":"ok","error":null,"results":2,"ms":300}""",
            line);
    }

    [Fact]
    public void Optional_fields_and_result_names()
    {
        new FileToolLog(_dir).Write(Record() with
        {
            Tool = "snow_order_item",
            Client = null,
            Result = ToolResult.TimedOut,
            Rule = "Ask, inherited from the category Software",
            Asked = true,
        });
        var json = JsonNode.Parse(Assert.Single(File.ReadAllLines(DayFile)))!.AsObject();
        Assert.Equal("timed out", (string?)json["result"]);
        Assert.True(json.ContainsKey("client"));
        Assert.Null(json["client"]);
        Assert.True((bool)json["asked"]!);
        Assert.False(json.ContainsKey("request"));
        Assert.False(json.ContainsKey("request_sys_id"));
        Assert.Equal(
            ["ok", "ordered", "denied", "timed out", "blocked", "refused", "error"],
            Enum.GetValues<ToolResult>().Select(ToolCallRecord.Name));
    }

    [Fact]
    public void Error_with_line_break_stays_one_line()
    {
        new FileToolLog(_dir).Write(Record(error: "bad \"x\"\nsecond"));
        var line = Assert.Single(File.ReadAllLines(DayFile));
        Assert.Equal("bad \"x\"\nsecond", ToolCallLogReader.Parse(line)!.Error);
    }

    [Fact]
    public async Task Search_line_has_tool_and_count_not_the_term()
    {
        var executor = new ToolExecutor(() => Fixtures.Settings(), Fixtures.Api(), new ListCache(), new FileToolLog(_dir), time: _time);
        await executor.ExecuteAsync("snow_search_items", Args.Of(new { query = "laptop" }), "Claude Code", TestContext.Current.CancellationToken);
        var text = File.ReadAllText(DayFile);
        var record = ToolCallLogReader.Parse(text)!;
        Assert.Equal(("snow_search_items", "Claude Code", ToolResult.Ok, 2), (record.Tool, record.Client, record.Result, record.Results));
        Assert.DoesNotContain("laptop", text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Error_line_keeps_one_line()
    {
        var api = Fixtures.Api();
        api.Failure = new Core.Session.SessionException("first line\nsecond \"quoted\" line");
        var executor = new ToolExecutor(() => Fixtures.Settings(), api, new ListCache(), new FileToolLog(_dir), time: _time);
        await executor.ExecuteAsync("snow_get_item", Args.Of(new { sys_id = Fixtures.Laptop }), TestContext.Current.CancellationToken);
        var record = ToolCallLogReader.Parse(Assert.Single(File.ReadAllLines(DayFile)))!;
        Assert.Equal(ToolResult.Error, record.Result);
        Assert.Equal("first line\nsecond \"quoted\" line", record.Error);
    }

    [Fact]
    public void Parallel_writers_lose_no_line()
    {
        // Two instances do not share a lock: only the file share mode keeps the lines apart.
        var a = new FileToolLog(_dir);
        var b = new FileToolLog(_dir);
        var error = new string('x', 2000);
        Parallel.Invoke(
            () => { for (var i = 0; i < 200; i++) { a.Write(Record(i, error)); } },
            () => { for (var i = 0; i < 200; i++) { b.Write(Record(i) with { Tool = "snow_search_items" }); } });
        var lines = File.ReadAllLines(DayFile);
        Assert.Equal(400, lines.Length);
        Assert.All(lines, l => Assert.NotNull(ToolCallLogReader.Parse(l)));
        Assert.Equal(200, lines.Count(l => l.Contains("snow_search_items", StringComparison.Ordinal)));
    }

    [Fact]
    public async Task Unwritable_folder_does_not_fail_the_call()
    {
        // A file where the log folder should be: the folder cannot be created.
        File.WriteAllText(_dir, "not a folder");
        try
        {
            var executor = new ToolExecutor(() => Fixtures.Settings(), Fixtures.Api(), new ListCache(), new FileToolLog(Path.Combine(_dir, "logs")), time: _time);
            var result = await executor.ExecuteAsync("snow_search_items", Args.Of(new { query = "laptop" }), TestContext.Current.CancellationToken);
            Assert.False(result.IsError, result.Text);
        }
        finally
        {
            File.Delete(_dir);
        }
    }

    [Fact]
    public async Task Blocked_tool_setting_logged_as_blocked()
    {
        var rules = new PermissionSettings { PeopleLookup = Access.Blocked };
        var log = new ListToolLog();
        var executor = new ToolExecutor(() => Fixtures.Settings(), Fixtures.Api(), new ListCache(), log, () => new PermissionLoad(rules, false), _time);
        await executor.ExecuteAsync("snow_find_user", Args.Of(new { query = "Max Muster" }), TestContext.Current.CancellationToken);
        var record = Assert.Single(log.Records);
        Assert.Equal((ToolResult.Blocked, "snow_find_user is blocked in Snow MCP Manager."), (record.Result, record.Error));
        Assert.DoesNotContain("Muster", JsonSerializer.Serialize(record, ToolCallRecord.Json), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Refusal_before_handler_logged()
    {
        var log = new ListToolLog();
        var executor = new ToolExecutor(() => Fixtures.Settings(), Fixtures.Api(), new ListCache(), log, time: _time);
        var ct = TestContext.Current.CancellationToken;
        await executor.ExecuteAsync("snow_get_item", Args.Of(new { sys_id = "nope" }), ct);
        await executor.ExecuteAsync("snow_unknown", Args.Of(new { }), ct);
        await executor.ExecuteAsync("snow_search_items", Args.Of(new { query = "laptop", extra = 1 }), ct);
        Assert.Equal(["snow_get_item", "snow_unknown", "snow_search_items"], log.Records.Select(r => r.Tool));
        Assert.All(log.Records, r => Assert.Equal(ToolResult.Error, r.Result));
        Assert.All(log.Records, r => Assert.NotNull(r.Error));
        Assert.Equal(new DateTime(2026, 12, 13, 8, 0, 0, DateTimeKind.Utc), log.Records[0].Time);
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, true);
        }
    }
}

/// <summary>Reader of the day files (design D4).</summary>
public sealed class ToolLogReaderTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("snowmcp-reader-").FullName;
    private readonly ManualTimeProvider _time = new();

    private static string Line(string tool, int minute, string day = "2026-12-13") =>
        $$"""{"time":"{{day}}T08:{{minute:00}}:00Z","tool":"{{tool}}","client":null,"result":"ok","error":null,"results":0,"ms":1}""" + "\n";

    private void Append(string file, string text) => File.AppendAllText(Path.Combine(_dir, file), text, new UTF8Encoding(false));

    [Fact]
    public void Reads_only_new_records()
    {
        var reader = new ToolCallLogReader(_dir, _time);
        Append("calls-20261213.jsonl", Line("snow_get_item", 0));
        Assert.Equal(["snow_get_item"], reader.ReadNew().Select(r => r.Tool));
        Assert.Empty(reader.ReadNew());
        Append("calls-20261213.jsonl", Line("snow_order_item", 5));
        Assert.Equal(["snow_order_item"], reader.ReadNew().Select(r => r.Tool));
        Assert.Equal(2, reader.ReadAll().Count);
    }

    [Fact]
    public void Partial_line_read_later()
    {
        var reader = new ToolCallLogReader(_dir, _time);
        var line = Line("snow_get_item", 0);
        Append("calls-20261213.jsonl", line[..20]);
        Assert.Empty(reader.ReadNew());
        Append("calls-20261213.jsonl", line[20..]);
        Assert.Equal(["snow_get_item"], reader.ReadNew().Select(r => r.Tool));
    }

    [Fact]
    public void Damaged_line_skipped()
    {
        Append("calls-20261213.jsonl", Line("snow_get_item", 0) + "not json\n" + "{\"tool\":\"no time\"}\n" + Line("snow_order_item", 5));
        Assert.Equal(["snow_get_item", "snow_order_item"], new ToolCallLogReader(_dir, _time).ReadNew().Select(r => r.Tool));
    }

    [Fact]
    public void New_day_file()
    {
        var reader = new ToolCallLogReader(_dir, _time);
        Append("calls-20261213.jsonl", Line("snow_get_item", 0));
        Assert.Single(reader.ReadNew());
        _time.Advance(TimeSpan.FromDays(1));
        Append("calls-20261214.jsonl", Line("snow_order_item", 0, "2026-12-14"));
        Assert.Equal(["snow_order_item"], reader.ReadNew().Select(r => r.Tool));
    }

    [Fact]
    public void Only_the_last_30_days()
    {
        Append("calls-20261101.jsonl", Line("snow_get_item", 0, "2026-11-01"));
        Append("calls-20261113.jsonl", Line("snow_search_items", 0, "2026-11-13"));
        Append("notes.txt", "x");
        Assert.Equal(["snow_search_items"], new ToolCallLogReader(_dir, _time).ReadAll().Select(r => r.Tool));
    }

    public void Dispose() => Directory.Delete(_dir, true);
}

/// <summary>CSV export (design D7).</summary>
public class ToolCallCsvTests
{
    private static readonly ToolCallRecord Order = new()
    {
        Time = new DateTime(2026, 12, 14, 8, 5, 12, DateTimeKind.Utc),
        Tool = "snow_order_item",
        Client = "Claude Code",
        Result = ToolResult.Ordered,
        Results = 1,
        Ms = 41230,
        SysId = Fixtures.Laptop,
        Rule = "Ask, set on the item",
        Asked = true,
        Request = "REQ0010001",
    };

    [Fact]
    public void Header_bom_and_semicolons()
    {
        var file = Path.Combine(Path.GetTempPath(), "snowmcp-" + Guid.NewGuid().ToString("N") + ".csv");
        try
        {
            ToolCallCsv.Write([Order], file, TimeZoneInfo.Utc);
            var bytes = File.ReadAllBytes(file);
            Assert.Equal([0xEF, 0xBB, 0xBF], bytes[..3]);
            var lines = File.ReadAllLines(file, Encoding.UTF8);
            Assert.Equal(["Time;Client;Tool;Result;Rule;Duration (s);Item sys_id;Request",
                $"2026-12-14 08:05:12;Claude Code;snow_order_item;ordered (asked);Ask, set on the item;41.2;{Fixtures.Laptop};REQ0010001"], lines);
        }
        finally
        {
            File.Delete(file);
        }
    }

    [Fact]
    public void Formula_prefixed()
    {
        Assert.Equal("'=SUM(A1)", ToolCallCsv.Cell("=SUM(A1)"));
        Assert.Equal("'+1", ToolCallCsv.Cell("+1"));
        Assert.Equal("'-1", ToolCallCsv.Cell("-1"));
        Assert.Equal("'@x", ToolCallCsv.Cell("@x"));
        Assert.Contains(";'=cmd;", ToolCallCsv.ToText([Order with { Client = "=cmd" }], TimeZoneInfo.Utc), StringComparison.Ordinal);
    }

    [Fact]
    public void Quotes_and_line_breaks()
    {
        Assert.Equal("\"a;b\"", ToolCallCsv.Cell("a;b"));
        Assert.Equal("\"say \"\"hi\"\"\"", ToolCallCsv.Cell("say \"hi\""));
        Assert.Equal("\"one\ntwo\"", ToolCallCsv.Cell("one\ntwo"));
        Assert.Equal("", ToolCallCsv.Cell(null));
    }
}

/// <summary>Retention (design D8).</summary>
public sealed class ToolLogRetentionTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("snowmcp-retention-").FullName;

    private string Touch(string name)
    {
        var path = Path.Combine(_dir, name);
        File.WriteAllText(path, "x");
        return path;
    }

    [Fact]
    public void Old_file_removed()
    {
        var old = Touch("calls-20261113.jsonl");
        var kept = Touch("calls-20261114.jsonl");
        var server = Touch("server-20261001.log");
        var service = Touch("service-20261001.log");
        Assert.Equal(3, ToolLogRetention.Run(_dir, new DateOnly(2026, 12, 14)));
        Assert.False(File.Exists(old));
        Assert.False(File.Exists(server));
        Assert.False(File.Exists(service));
        Assert.True(File.Exists(kept));
    }

    [Fact]
    public void Unknown_file_kept()
    {
        var notes = Touch("notes.txt");
        var other = Touch("calls-old.jsonl");
        var foreign = Touch("edge-20200101.log");
        ToolLogRetention.Run(_dir, new DateOnly(2026, 12, 14));
        Assert.True(File.Exists(notes) && File.Exists(other) && File.Exists(foreign));
    }

    [Fact]
    public void Missing_folder_is_fine() => Assert.Equal(0, ToolLogRetention.Run(Path.Combine(_dir, "none"), new DateOnly(2026, 12, 14)));

    [Fact]
    public void Locked_file_skipped()
    {
        Assert.SkipUnless(OperatingSystem.IsWindows(), "Only Windows refuses to delete an open file.");
        var locked = Touch("calls-20261001.jsonl");
        var old = Touch("calls-20261002.jsonl");
        using (new FileStream(locked, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            Assert.Equal(1, ToolLogRetention.Run(_dir, new DateOnly(2026, 12, 14)));
        }

        Assert.True(File.Exists(locked));
        Assert.False(File.Exists(old));
    }

    public void Dispose() => Directory.Delete(_dir, true);
}
