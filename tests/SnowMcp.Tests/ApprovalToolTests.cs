using System.Text.Json.Nodes;
using SnowMcp.Core.Permissions;
using SnowMcp.Core.Tools;

namespace SnowMcp.Tests;

public class ApprovalToolTests
{
    private const string Me = "DYNAMIC90d1921e5f510100a9ad2572f2b477fe";
    private const string Table = "/api/now/table/";
    private const string Own = "c0000000000000000000000000000001";
    private const string Max = "a0000000000000000000000000000001";
    private const string Open = "a0000000000000000000000000000003";
    private const string Tool = "snow_list_my_approvals";

    private readonly FakeSnowApi _api = new FakeSnowApi()
        .On(Table + "sys_user_delegate?", "delegations.json")
        .On(Table + "sysapproval_approver?", "pending-approvals.json")
        .On(Table + "sc_req_item?", "approval-ritms.json")
        .On(Table + "sc_item_option_mtom?", "approval-options.json")
        .On(Table + "sc_request?", "approval-requests.json");

    private readonly PermissionSettings _rules = new();
    private readonly ListToolLog _log = new();

    // 2026-12-13 08:00 UTC.
    private readonly ManualTimeProvider _time = new();

    private static string Q(string query) => "sysparm_query=" + Uri.EscapeDataString(query);

    private ToolExecutor Executor() =>
        new(() => Fixtures.Settings(), _api, new ListCache(), _log, () => new PermissionLoad(_rules.Clone(), false), _time);

    private async Task<ToolCallResult> Run(object args) =>
        await Executor().ExecuteAsync(Tool, Args.Of(args), TestContext.Current.CancellationToken);

    private async Task<JsonNode> Json(object args)
    {
        var r = await Run(args);
        Assert.False(r.IsError, r.Text);
        return JsonNode.Parse(r.Text)!;
    }

    private string ApprovalCall => _api.Calls.Single(c => c.StartsWith(Table + "sysapproval_approver?", StringComparison.Ordinal));

    [Fact]
    public async Task Own_and_delegated_approvals_with_details()
    {
        var json = await Json(new { });
        var list = json["approvals"]!.AsArray();
        Assert.Equal(3, list.Count);

        var own = list[0]!;
        Assert.Equal(Own, (string?)own["sys_id"]);
        Assert.Equal("sc_req_item", (string?)own["type"]);
        Assert.Equal("RITM0010001", (string?)own["document"]);
        Assert.Equal("2026-12-10 06:00:00", (string?)own["created"]);
        Assert.Equal(3, (int)own["age_days"]!);
        Assert.Equal("2026-12-15 17:00:00", (string?)own["due_date"]);
        Assert.Null(own["on_behalf_of"]);
        Assert.Equal($"https://snow.example.local/sp?id=approval&table=sysapproval_approver&sys_id={Own}", (string?)own["url"]);
        Assert.Equal("RITM0010001", (string?)own["number"]);
        Assert.Equal("Laptop", (string?)own["item"]);
        Assert.Equal("Max Muster", (string?)own["requested_for"]);
        Assert.Equal("Erika Beispiel", (string?)own["opened_by"]);
        Assert.Equal("Laptop for Max Muster", (string?)own["short_description"]);
        Assert.Equal("$1,200.00", (string?)own["price"]);
        var value = Assert.Single(own["values"]!.AsArray())!;
        Assert.Equal("Model", (string?)value["label"]);
        Assert.Equal("14 inch", (string?)value["value"]);

        var delegated = list[1]!;
        Assert.Equal("Max Muster", (string?)delegated["on_behalf_of"]);
        Assert.Equal("REQ0010001", (string?)delegated["number"]);
        Assert.Equal("Max Muster", (string?)delegated["requested_for"]);
        Assert.Null(delegated["price"]);
        Assert.Null(delegated["values"]);
        Assert.Null(delegated["due_date"]);

        var change = list[2]!;
        Assert.Equal("change_request", (string?)change["type"]);
        Assert.Equal("CHG0010001", (string?)change["document"]);
        Assert.Equal(0, (int)change["age_days"]!);
        Assert.Null(change["number"]);

        Assert.Empty(_api.Posts);
        Assert.Equal(5, _api.Calls.Count);
        Assert.DoesNotContain("Secret123", json.ToJsonString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Exact_queries()
    {
        await Json(new { });
        Assert.Contains(Q($"delegate{Me}^approvals=true"), _api.Calls[0], StringComparison.Ordinal);
        Assert.Contains(Q($"state=requested^approver{Me}^ORapproverIN{Max},{Open}^ORDERBYDESCsys_created_on"), _api.Calls[1], StringComparison.Ordinal);
        Assert.Contains("sysparm_display_value=all&sysparm_limit=20&sysparm_offset=0", _api.Calls[1], StringComparison.Ordinal);
        Assert.Contains(Q("sys_idINd0000000000000000000000000000001"), _api.Calls[2], StringComparison.Ordinal);
        Assert.Contains(Q("request_itemINd0000000000000000000000000000001^ORDERBYsc_item_option.order"), _api.Calls[3], StringComparison.Ordinal);
        Assert.StartsWith(Table + "sc_request?" + Q("sys_idINf0000000000000000000000000000001"), _api.Calls[4], StringComparison.Ordinal);
    }

    [Fact]
    public async Task Delegation_ended_is_left_out()
    {
        await Json(new { });
        Assert.DoesNotContain("a0000000000000000000000000000002", ApprovalCall, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Without_delegations_only_me()
    {
        _api.On(Table + "sys_user_delegate?", """{"result":[]}""");
        await Json(new { });
        Assert.Contains(Q($"state=requested^approver{Me}^ORDERBYDESCsys_created_on") + "&", ApprovalCall, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Nothing_waiting()
    {
        _api.On(Table + "sysapproval_approver?", """{"result":[]}""");
        var json = await Json(new { });
        Assert.Empty(json["approvals"]!.AsArray());
        Assert.Null(json["next_offset"]);
        Assert.Equal(2, _api.Calls.Count);
    }

    [Fact]
    public async Task Details_not_readable()
    {
        _api.On(Table + "sc_req_item?", """{"error":{"message":"User Not Authorized"}}""", 403);
        _api.On(Table + "sc_item_option_mtom?", """{"error":{"message":"User Not Authorized"}}""", 403);
        var own = (await Json(new { }))["approvals"]![0]!;
        Assert.Equal(Own, (string?)own["sys_id"]);
        Assert.Equal("RITM0010001", (string?)own["document"]);
        Assert.NotNull(own["url"]);
        Assert.Null(own["item"]);
        Assert.Null(own["values"]);
    }

    [Fact]
    public async Task Approval_list_refused_fails_the_tool()
    {
        _api.On(Table + "sysapproval_approver?", """{"error":{"message":"User Not Authorized"}}""", 403);
        Assert.True((await Run(new { })).IsError);
    }

    [Fact]
    public async Task Hidden_item()
    {
        _rules.Set(Level.Item, "e0000000000000000000000000000001", new LevelRule(Access.Blocked, null));
        var own = (await Json(new { }))["approvals"]![0]!;
        Assert.Equal("(hidden)", (string?)own["item"]);
        Assert.Null(own["values"]);
        Assert.Null(own["short_description"]);
        Assert.Equal("RITM0010001", (string?)own["number"]);
        Assert.Equal("Max Muster", (string?)own["requested_for"]);
        Assert.NotNull(own["url"]);
    }

    [Theory]
    [InlineData("2026-12-14", "2026-12-14 00:00:00")]
    [InlineData("2026-12-14T08:00:00Z", "2026-12-14 08:00:00")]
    public async Task Since_goes_into_the_query(string since, string expected)
    {
        await Json(new { since });
        Assert.Contains(Uri.EscapeDataString($"^sys_created_on>={expected}^ORDERBYDESCsys_created_on"), ApprovalCall, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData("2026-12-14^ORstate=approved")]
    [InlineData("2026-02-30")]
    [InlineData("14.12.2026")]
    [InlineData("2026-12-14T08:00:00+01:00")]
    [InlineData("yesterday")]
    public async Task Since_refused(string since)
    {
        var r = await Run(new { since });
        Assert.True(r.IsError);
        Assert.Equal("since must be a date like 2026-12-14 or a UTC time like 2026-12-14T08:00:00Z.", r.Text);
        Assert.Empty(_api.Calls);
    }

    [Fact]
    public async Task Paging()
    {
        var json = await Json(new { limit = 3, offset = 6 });
        Assert.Equal(9, (int)json["next_offset"]!);
        Assert.Contains("sysparm_limit=3&sysparm_offset=6", ApprovalCall, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Blocked_setting_hides_and_refuses()
    {
        _rules.Approvals = Access.Blocked;
        Assert.DoesNotContain(Executor().VisibleTools(), t => t.Name == Tool);
        var r = await Run(new { });
        Assert.Equal("snow_list_my_approvals is blocked in Snow MCP Manager.", r.Text);
        Assert.Empty(_api.Calls);
    }

    [Fact]
    public void Read_only_and_listed()
    {
        Assert.True(ToolExecutor.Find(Tool)!.ReadOnly);
        Assert.Contains(Executor().VisibleTools(), t => t.Name == Tool);
        Assert.Contains(Tool, ServerInstructions.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Log_line_holds_the_count_only()
    {
        var cache = new ListCache();
        await new ToolExecutor(() => Fixtures.Settings(), _api, cache, _log, () => new PermissionLoad(_rules.Clone(), false), _time)
            .ExecuteAsync(Tool, Args.Of(new { }), TestContext.Current.CancellationToken);
        var line = Assert.Single(_log.Records);
        Assert.Equal(Tool, line.Tool);
        Assert.Equal(ToolResult.Ok, line.Result);
        Assert.Null(line.Error);
        Assert.Equal(3, line.Results);
        Assert.Null(line.SysId);
        Assert.Null(line.Rule);
        Assert.False(line.Asked);
        Assert.Null(line.Request);
        Assert.Empty(cache.Batches);
    }
}
