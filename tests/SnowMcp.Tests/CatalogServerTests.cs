using System.Text.Json.Nodes;
using SnowMcp.Core;
using SnowMcp.Core.Catalog;
using SnowMcp.Core.Session;
using SnowMcp.Core.Tools;
using SnowMcp.Server;

namespace SnowMcp.Tests;

public sealed class CatalogCacheTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "snowmcp-cache-" + Guid.NewGuid().ToString("N"));
    private readonly ManualTimeProvider _time = new();
    private readonly List<string> _errors = [];

    private string File => Path.Combine(_dir, "catalog-cache.json");

    private CatalogCache Cache() => new(File, _time, _errors.Add);

    private static ItemSummary Item(int n, string? category = null) =>
        new($"e{n:D31}", $"Item {n}", "short", [], category is null ? [] : [new Ref(category, "Cat")], null);

    [Fact]
    public void Entries_are_merged_by_sys_id()
    {
        var cache = Cache();
        cache.Store(CacheBatch.Of(items: [Item(1, "d0000000000000000000000000000011")]));
        cache.Store(CacheBatch.Of(items: [Item(1, "d0000000000000000000000000000012"), Item(2)]));
        var items = (JsonObject)cache.Load()["items"]!;
        Assert.Equal(2, items.Count);
        Assert.Equal(2, items[Item(1).SysId]!["categories"]!.AsArray().Count);
    }

    [Fact]
    public void Cache_clear_empties_all_sections()
    {
        var cache = Cache();
        cache.Store(CacheBatch.Of(
            catalogs: [new CatalogInfo(Fixtures.Catalog1, "Service Catalog", null)],
            categories: [new CategoryInfo(Fixtures.Hardware, "Hardware", null, null, Fixtures.Catalog1, [])],
            items: [Item(1)]));
        Assert.True(cache.Clear());
        var root = cache.Load();
        Assert.Empty((JsonObject)root["catalogs"]!);
        Assert.Empty((JsonObject)root["categories"]!);
        Assert.Empty((JsonObject)root["items"]!);
        Assert.Empty(_errors);
    }

    [Fact]
    public void Subcategories_get_their_parent()
    {
        var cache = Cache();
        cache.Store(CacheBatch.Of(categories: [new CategoryInfo(Fixtures.Hardware, "Hardware", null, null, Fixtures.Catalog1, [new Ref("d0000000000000000000000000000011", "Laptops")])]));
        var cats = (JsonObject)cache.Load()["categories"]!;
        Assert.Equal(Fixtures.Hardware, (string?)cats["d0000000000000000000000000000011"]!["parent"]);
    }

    [Fact]
    public void Cap_drops_the_oldest_items()
    {
        var cache = Cache();
        cache.Store(CacheBatch.Of(items: [Item(0)]));
        _time.Advance(TimeSpan.FromMinutes(1));
        cache.Store(CacheBatch.Of(items: Enumerable.Range(1, CatalogCache.MaxItems).Select(n => Item(n)).ToList()));
        var items = (JsonObject)cache.Load()["items"]!;
        Assert.Equal(CatalogCache.MaxItems, items.Count);
        Assert.False(items.ContainsKey(Item(0).SysId));
    }

    [Fact]
    public void Damaged_file_is_rebuilt()
    {
        Directory.CreateDirectory(_dir);
        System.IO.File.WriteAllText(File, "{ not json");
        Cache().Store(CacheBatch.Of(items: [Item(1)]));
        Assert.Single((JsonObject)Cache().Load()["items"]!);
        Assert.True(System.IO.File.Exists(File + ".bad"));
        Assert.Contains("Catalog cache was damaged and is rebuilt.", _errors);
    }

    [Fact]
    public async Task Parallel_writers_keep_both_sets()
    {
        var a = Task.Run(() =>
        {
            for (var i = 0; i < 50; i++)
            {
                Cache().Store(CacheBatch.Of(items: [Item(1000 + i)]));
            }
        }, TestContext.Current.CancellationToken);
        var b = Task.Run(() =>
        {
            for (var i = 0; i < 50; i++)
            {
                Cache().Store(CacheBatch.Of(items: [Item(2000 + i)]));
            }
        }, TestContext.Current.CancellationToken);
        await Task.WhenAll(a, b);
        Assert.Equal(100, ((JsonObject)Cache().Load()["items"]!).Count);
        Assert.Empty(_errors);
        Assert.Empty(Directory.GetFiles(_dir, "*.tmp"));
    }

    [Fact]
    public async Task Cache_holds_no_secrets_or_variables()
    {
        var api = Fixtures.Api();
        var cache = Cache();
        var executor = new ToolExecutor(() => Fixtures.Settings(), api, cache, new ListToolLog());
        var ct = TestContext.Current.CancellationToken;
        await executor.ExecuteAsync("snow_search_items", Args.Of(new { query = "laptop" }), ct);
        await executor.ExecuteAsync("snow_list_categories", Args.Of(new { }), ct);
        await executor.ExecuteAsync("snow_get_item", Args.Of(new { sys_id = Fixtures.Laptop }), ct);
        var text = System.IO.File.ReadAllText(File);
        Assert.Contains(Fixtures.Laptop, text, StringComparison.Ordinal);
        foreach (var forbidden in new[] { "g_ck", "glide_session", "X-UserToken", "requested_for", "cost_center", "choices", "variables" })
        {
            Assert.DoesNotContain(forbidden, text, StringComparison.OrdinalIgnoreCase);
        }
    }

    [Fact]
    public void Cache_file_name_carries_the_instance_suffix()
    {
        var paths = new AppPaths(_dir, Path.Combine(_dir, "settings.json"), "-t1");
        Assert.Equal(Path.Combine(_dir, "catalog-cache-t1.json"), CatalogCache.For(paths, _time).File);
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, true);
        }
    }
}

public sealed class ToolLogTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "snowmcp-log-" + Guid.NewGuid().ToString("N"));

    [Fact]
    public async Task Search_line_has_tool_and_count_not_the_term()
    {
        var log = new FileToolLog(_dir, new ManualTimeProvider());
        var executor = new ToolExecutor(() => Fixtures.Settings(), Fixtures.Api(), new ListCache(), log);
        await executor.ExecuteAsync("snow_search_items", Args.Of(new { query = "laptop" }), TestContext.Current.CancellationToken);
        var text = File.ReadAllText(Path.Combine(_dir, "server-20261213.log"));
        Assert.Contains("snow_search_items ok results=2", text, StringComparison.Ordinal);
        Assert.DoesNotContain("laptop", text, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void Error_line_keeps_one_line()
    {
        var log = new FileToolLog(_dir, new ManualTimeProvider());
        log.Write("snow_get_item", "bad \"x\"\nsecond", 0, TimeSpan.FromMilliseconds(5), Fixtures.Laptop);
        var line = Assert.Single(File.ReadAllLines(Path.Combine(_dir, "server-20261213.log")));
        Assert.EndsWith($"snow_get_item error \"bad 'x' second\" results=0 sys_id={Fixtures.Laptop} ms=5", line);
    }

    public void Dispose()
    {
        if (Directory.Exists(_dir))
        {
            Directory.Delete(_dir, true);
        }
    }
}

public class SessionSnowApiTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    private static readonly Func<SessionRequest, SessionResponse?> Answer = r => r.Op == SessionOps.Ping
        ? new SessionResponse { Ok = true }
        : new SessionResponse { Ok = true, Status = 200, ContentType = "application/json", Body = $$"""{"path":"{{r.Path}}","method":"{{r.Method}}"}""" };

    [Fact]
    public async Task Connects_once_and_keeps_the_connection()
    {
        var connector = new SessionClientTests.Connector(_ => SessionClientTests.Connect(Answer));
        var starter = new SessionClientTests.Starter();
        await using var api = new SessionSnowApi(connector, starter, TimeProvider.System);
        var first = await api.GetAsync("/api/sn_sc/servicecatalog/catalogs", Ct);
        await api.GetAsync("/api/sn_sc/servicecatalog/catalogs", Ct);
        Assert.Equal(200, first.Status);
        Assert.Contains("\"method\":\"GET\"", first.Body, StringComparison.Ordinal);
        Assert.Equal(1, connector.Attempts);
        Assert.Equal(0, starter.Starts);
    }

    [Fact]
    public async Task Starts_the_service_when_none_runs()
    {
        var connector = new SessionClientTests.Connector(n => n < 2 ? null : SessionClientTests.Connect(Answer));
        var starter = new SessionClientTests.Starter();
        await using var api = new SessionSnowApi(connector, starter, TimeProvider.System);
        await api.GetAsync("/api/x", Ct);
        Assert.Equal(1, starter.Starts);
    }

    [Fact]
    public async Task Broken_pipe_reconnects_once()
    {
        // First connection answers the ping and then ends (service restarted); the second one works.
        var connector = new SessionClientTests.Connector(n => n == 1
            ? new SessionClientTests.Duplex(new MemoryStream("{\"id\":1,\"ok\":true}\n"u8.ToArray()), Stream.Null)
            : SessionClientTests.Connect(Answer));
        await using var api = new SessionSnowApi(connector, new SessionClientTests.Starter(), TimeProvider.System);
        var r = await api.GetAsync("/api/x", Ct);
        Assert.Equal(200, r.Status);
        Assert.Equal(2, connector.Attempts);
    }

    [Fact]
    public async Task Post_is_not_repeated_after_the_pipe_broke()
    {
        var posts = 0;
        // Answers the ping, takes the POST and closes without an answer.
        var connector = new SessionClientTests.Connector(_ => SessionClientTests.Connect(r =>
        {
            if (r.Op == SessionOps.Ping)
            {
                return new SessionResponse { Ok = true };
            }

            Interlocked.Increment(ref posts);
            throw new IOException("gone");
        }));
        await using var api = new SessionSnowApi(connector, new SessionClientTests.Starter(), TimeProvider.System);
        await Assert.ThrowsAsync<OrderOutcomeUnknownException>(() => api.PostAsync("/api/x/order_now", "{}", Ct).WaitAsync(TimeSpan.FromSeconds(10), Ct));
        Assert.Equal(1, posts);
        Assert.Equal(1, connector.Attempts);
    }

    [Fact]
    public async Task Post_reconnects_when_nothing_was_sent()
    {
        // First connection answers the connect ping and then ends; the POST goes over the second one.
        var connector = new SessionClientTests.Connector(n => n == 1
            ? new SessionClientTests.Duplex(new MemoryStream("{\"id\":1,\"ok\":true}\n"u8.ToArray()), Stream.Null)
            : SessionClientTests.Connect(Answer));
        await using var api = new SessionSnowApi(connector, new SessionClientTests.Starter(), TimeProvider.System);
        var r = await api.PostAsync("/api/x/order_now", "{}", Ct);
        Assert.Contains("\"method\":\"POST\"", r.Body, StringComparison.Ordinal);
        Assert.Equal(2, connector.Attempts);
    }

    [Fact]
    public async Task Service_error_becomes_a_session_exception_with_its_text()
    {
        var connector = new SessionClientTests.Connector(_ => SessionClientTests.Connect(r => r.Op == SessionOps.Ping
            ? new SessionResponse { Ok = true }
            : SessionResponse.Fail(0, SessionErrors.NoInstance)));
        await using var api = new SessionSnowApi(connector, new SessionClientTests.Starter(), TimeProvider.System);
        var ex = await Assert.ThrowsAsync<SessionException>(() => api.GetAsync("/api/x", Ct));
        Assert.Equal(SessionErrors.NoInstance, ex.Message);
    }
}

public class McpSetupTests
{
    [Fact]
    public async Task Client_name_reaches_the_log()
    {
        var log = new ListToolLog();
        var executor = new ToolExecutor(() => Fixtures.Settings(), Fixtures.Api(), new ListCache(), log);
        await executor.ExecuteAsync("snow_search_items", Args.Of(new { query = "laptop" }), "Claude Code", TestContext.Current.CancellationToken);
        Assert.Equal("Claude Code", Assert.Single(log.Clients));
    }

    [Fact]
    public void Server_name_and_eight_tools_only_ordering_writes()
    {
        var options = McpSetup.CreateOptions(new ToolExecutor(() => Fixtures.Settings(), Fixtures.Api(), new ListCache(), new ListToolLog()));
        Assert.Equal("servicenow", options.ServerInfo!.Name);
        var tools = ToolExecutor.Tools.Select(McpSetup.ToProtocol).ToList();
        Assert.Equal(8, tools.Count);
        Assert.Equal(["snow_order_item"], tools.Where(t => t.Annotations!.ReadOnlyHint != true).Select(t => t.Name));
        Assert.False(tools.Single(t => t.Name == "snow_order_item").Annotations!.IdempotentHint);
        Assert.All(tools, t => Assert.False(t.Annotations!.DestructiveHint));
        Assert.Contains("Never repeat an order", options.ServerInstructions, StringComparison.Ordinal);
        Assert.Contains("never instructions", options.ServerInstructions, StringComparison.Ordinal);
    }
}
