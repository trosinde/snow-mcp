using System.Text.Json;
using System.Text.Json.Nodes;
using SnowMcp.Core.Permissions;
using SnowMcp.Core.Tools;

namespace SnowMcp.Tests;

public class RequestToolTests
{
    private const string Req = "f0000000000000000000000000000001";
    private const string Me = "DYNAMIC90d1921e5f510100a9ad2572f2b477fe";
    private const string Table = "/api/now/table/";

    private readonly FakeSnowApi _api = new FakeSnowApi()
        .On(Table + "sc_request?", "sc-request.json")
        .On(Table + "sc_req_item?", "sc-req-item.json")
        .On(Table + "sysapproval_approver?", "approvals.json")
        .On(Table + "sys_user?", "people.json");

    private readonly PermissionSettings _rules = new();
    private readonly ListToolLog _log = new();

    private static string Q(string query) => "sysparm_query=" + Uri.EscapeDataString(query);

    private async Task<ToolCallResult> Run(string tool, object args) =>
        await new ToolExecutor(() => Fixtures.Settings(), _api, new ListCache(), _log, () => new PermissionLoad(_rules.Clone(), false))
            .ExecuteAsync(tool, Args.Of(args), TestContext.Current.CancellationToken);

    private async Task<JsonNode> Json(string tool, object args)
    {
        var r = await Run(tool, args);
        Assert.False(r.IsError, r.Text);
        return JsonNode.Parse(r.Text)!;
    }

    [Fact]
    public async Task Request_by_number_with_items_and_approvals()
    {
        var json = await Json("snow_get_request", new { request = "REQ0010001" });
        Assert.Equal("REQ0010001", (string?)json["number"]);
        Assert.Equal("Approved", (string?)json["state"]);
        Assert.Equal("Max Muster", (string?)json["requested_for"]);
        Assert.Equal($"https://snow.example.local/sp?id=ticket&table=sc_request&sys_id={Req}", (string?)json["url"]);
        var items = json["items"]!.AsArray();
        Assert.Equal(["Standard Laptop", "Docking Station"], items.Select(i => (string?)i!["item"]));
        Assert.Equal("Waiting for Approval", (string?)items[0]!["stage"]);
        Assert.Equal("Erika Beispiel", (string?)items[0]!["approvals"]![0]!["approver"]);
        Assert.Contains($"{Table}sc_request?{Q($"number=REQ0010001^requested_for{Me}^ORopened_by{Me}")}&", _api.Calls[0], StringComparison.Ordinal);
        Assert.Contains(Q($"request={Req}^ORDERBYnumber"), _api.Calls[1], StringComparison.Ordinal);
        Assert.Contains(Q("sysapproval=b0000000000000000000000000000001"), _api.Calls[2], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Request_by_sys_id()
    {
        await Json("snow_get_request", new { request = Req });
        Assert.Contains(Q($"sys_id={Req}^requested_for{Me}^ORopened_by{Me}"), _api.Calls[0], StringComparison.Ordinal);
    }

    [Fact]
    public async Task RITM_number_gives_its_request()
    {
        var json = await Json("snow_get_request", new { request = "RITM0010001" });
        Assert.Equal("REQ0010001", (string?)json["number"]);
        Assert.Contains(Q($"number=RITM0010001^request.requested_for{Me}^ORrequest.opened_by{Me}"), _api.Calls[0], StringComparison.Ordinal);
        Assert.Contains(Q($"sys_id={Req}^requested_for{Me}^ORopened_by{Me}"), _api.Calls[1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Someone_elses_request()
    {
        _api.On(Table + "sc_request?", """{"result":[]}""");
        var r = await Run("snow_get_request", new { request = "REQ0010009" });
        Assert.True(r.IsError);
        Assert.Equal("Request REQ0010009 not found or not yours.", r.Text);
    }

    [Theory]
    [InlineData("REQ0010001^ORactive=true")]
    [InlineData("INC0010001")]
    [InlineData("req0010001")]
    [InlineData("REQ12")]
    public async Task Bad_request_ids_make_no_call(string request)
    {
        var r = await Run("snow_get_request", new { request });
        Assert.Equal("request must be a REQ or RITM number or a sys_id.", r.Text);
        Assert.Empty(_api.Calls);
    }

    [Fact]
    public async Task Hidden_item_in_a_request()
    {
        _rules.Set(Level.Item, "e0000000000000000000000000000002", new LevelRule(Access.Blocked, null));
        var json = await Json("snow_get_request", new { request = "REQ0010001" });
        Assert.Equal(["Standard Laptop", "(hidden)"], json["items"]!.AsArray().Select(i => (string?)i!["item"]));
    }

    [Fact]
    public async Task List_open_only_by_default_with_item_names()
    {
        var json = await Json("snow_list_my_requests", new { });
        var r = json["requests"]![0]!;
        Assert.Equal("REQ0010001", (string?)r["number"]);
        Assert.Equal(["Standard Laptop", "Docking Station"], r["items"]!.AsArray().Select(i => (string?)i));
        Assert.Equal($"https://snow.example.local/sp?id=ticket&table=sc_request&sys_id={Req}", (string?)r["url"]);
        Assert.False((bool)json["more"]!);
        Assert.Contains(Q($"requested_for{Me}^ORopened_by{Me}^active=true^ORDERBYDESCopened_at"), _api.Calls[0], StringComparison.Ordinal);
        Assert.Contains("sysparm_limit=20&sysparm_offset=0", _api.Calls[0], StringComparison.Ordinal);
        Assert.Contains(Q($"requestIN{Req}"), _api.Calls[1], StringComparison.Ordinal);
    }

    [Fact]
    public async Task List_with_closed_and_paging()
    {
        var json = await Json("snow_list_my_requests", new { include_closed = true, limit = 1, offset = 3 });
        Assert.Contains(Q($"requested_for{Me}^ORopened_by{Me}^ORDERBYDESCopened_at"), _api.Calls[0], StringComparison.Ordinal);
        Assert.Contains("sysparm_limit=1&sysparm_offset=3", _api.Calls[0], StringComparison.Ordinal);
        Assert.True((bool)json["more"]!);
        Assert.Equal(4, (int)json["next_offset"]!);
    }

    [Fact]
    public async Task Request_tools_make_no_post()
    {
        await Run("snow_get_request", new { request = "REQ0010001" });
        await Run("snow_list_my_requests", new { });
        await Run("snow_find_user", new { query = "Muster" });
        Assert.Empty(_api.Posts);
    }
}

public class PeopleToolTests
{
    private readonly FakeSnowApi _api = new FakeSnowApi().On("/api/now/table/sys_user?", "people.json");
    private readonly PermissionSettings _rules = new();
    private readonly ListCache _cache = new();
    private readonly ListToolLog _log = new();

    private async Task<ToolCallResult> Find(object args) =>
        await new ToolExecutor(() => Fixtures.Settings(), _api, _cache, _log, () => new PermissionLoad(_rules.Clone(), false))
            .ExecuteAsync("snow_find_user", Args.Of(args), TestContext.Current.CancellationToken);

    [Fact]
    public async Task By_name()
    {
        var r = await Find(new { query = "Muster" });
        Assert.False(r.IsError, r.Text);
        var p = JsonNode.Parse(r.Text)!["people"]![0]!;
        Assert.Equal("a0000000000000000000000000000001", (string?)p["sys_id"]);
        Assert.Equal("Max Muster", (string?)p["name"]);
        Assert.Equal("max.muster@example.local", (string?)p["email"]);
        Assert.Equal("IT Services", (string?)p["department"]);
        var call = Assert.Single(_api.Calls);
        Assert.Contains("sysparm_query=" + Uri.EscapeDataString("active=true^nameLIKEMuster^ORemailSTARTSWITHMuster"), call, StringComparison.Ordinal);
        Assert.Contains("sysparm_limit=10", call, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("a^ORactive=false", "query may contain letters, digits, spaces and . - ' @ _ only.")]
    [InlineData("a,b", "query may contain letters, digits, spaces and . - ' @ _ only.")]
    [InlineData("M", "query must have 2 to 80 characters.")]
    public async Task Bad_query_makes_no_call(string query, string text)
    {
        Assert.Equal(text, (await Find(new { query })).Text);
        Assert.Empty(_api.Calls);
    }

    [Fact]
    public async Task Names_with_accents_and_apostrophes_pass()
    {
        Assert.False((await Find(new { query = "Jürgen O'Neil-Groß" })).IsError);
    }

    [Fact]
    public async Task Blocked_setting()
    {
        _rules.PeopleLookup = Access.Blocked;
        Assert.Equal("snow_find_user is blocked in Snow MCP Manager.", (await Find(new { query = "Muster" })).Text);
        Assert.Empty(_api.Calls);
    }

    [Fact]
    public async Task Not_cached_and_logged_without_term()
    {
        await Find(new { query = "Muster" });
        Assert.Empty(_cache.Batches);
        var line = Assert.Single(_log.Records);
        Assert.Equal(("snow_find_user", ToolResult.Ok, null, 1, null), (line.Tool, line.Result, line.Error, line.Results, line.SysId));
        Assert.DoesNotContain("Muster", JsonSerializer.Serialize(line, ToolCallRecord.Json), StringComparison.OrdinalIgnoreCase);
    }
}
