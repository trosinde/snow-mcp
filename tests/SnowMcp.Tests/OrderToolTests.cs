using System.Text.Json.Nodes;
using SnowMcp.Core.Approval;
using SnowMcp.Core.Catalog;
using SnowMcp.Core.Permissions;
using SnowMcp.Core.Tools;

namespace SnowMcp.Tests;

/// <summary>Approval gate that records the request and answers as told.</summary>
internal sealed class FakeGate(ApprovalOutcome outcome) : IApprovalGate
{
    public List<ApprovalRequest> Requests { get; } = [];

    public TimeSpan Timeout => TimeSpan.FromMinutes(2);

    public Task<ApprovalOutcome> RequestAsync(ApprovalRequest request, CancellationToken cancellationToken)
    {
        Requests.Add(request);
        return Task.FromResult(outcome);
    }
}

public class OrderClientTests
{
    [Fact]
    public void Body_is_quantity_one_and_string_values() =>
        Assert.Equal("""{"sysparm_quantity":"1","variables":{"model":"14","note":"^ORactive=false"}}""",
            OrderClient.Body(new Dictionary<string, string> { ["model"] = "14", ["note"] = "^ORactive=false" }));

    [Fact]
    public async Task Answer_parsed()
    {
        var api = new FakeSnowApi().On("POST /api/sn_sc/servicecatalog/items/", "order-now.json");
        var placed = await new OrderClient(api).OrderAsync(Fixtures.Laptop, new Dictionary<string, string>(), TestContext.Current.CancellationToken);
        Assert.Equal(new OrderPlaced("REQ0010001", "f0000000000000000000000000000001"), placed);
        Assert.Equal($"/api/sn_sc/servicecatalog/items/{Fixtures.Laptop}/order_now", Assert.Single(api.Posts).Path);
    }

    [Fact]
    public async Task Error_status_gives_the_refused_text()
    {
        var api = new FakeSnowApi().On("POST /api/sn_sc/servicecatalog/items/", "order-now-400.json", 400);
        var ex = await Assert.ThrowsAsync<OrderRefusedException>(() =>
            new OrderClient(api).OrderAsync(Fixtures.Laptop, new Dictionary<string, string>(), TestContext.Current.CancellationToken));
        Assert.Equal("ServiceNow refused the order (HTTP 400): Mandatory variable missing", ex.Message);
    }

    [Fact]
    public async Task Long_error_message_is_cut_to_500()
    {
        var api = new FakeSnowApi().On("POST /api/", "{\"error\":{\"message\":\"" + new string('x', 900) + "\"}}", 500);
        var ex = await Assert.ThrowsAsync<OrderRefusedException>(() =>
            new OrderClient(api).OrderAsync(Fixtures.Laptop, new Dictionary<string, string>(), TestContext.Current.CancellationToken));
        Assert.Equal("ServiceNow refused the order (HTTP 500): ".Length + 500, ex.Message.Length);
    }
}

public class OrderToolTests
{
    private const string Max = "a0000000000000000000000000000001";

    private readonly FakeSnowApi _api = Fixtures.Api()
        .On("POST /api/sn_sc/servicecatalog/items/", "order-now.json")
        .On($"/api/now/table/sys_user/{Max}", """{"result":{"name":"Max Muster"}}""")
        .On($"/api/sn_sc/servicecatalog/categories/{Laptops}", "{\"result\":{\"sys_id\":\"" + Laptops + "\",\"title\":\"Laptops\",\"parent\":{\"value\":\"" + Fixtures.Hardware + "\"},\"subcategories\":[]}}");

    private const string Laptops = "d0000000000000000000000000000011";

    private readonly PermissionSettings _rules = new();
    private readonly ListToolLog _log = new();
    private IApprovalGate? _gate = new FakeGate(ApprovalOutcome.Approved);

    private static readonly object Valid = new { sys_id = Fixtures.Laptop, variables = new { requested_for = Max, model = "14", comments = "Projekt Phoenix" } };

    private async Task<ToolCallResult> Order(object args) =>
        await new ToolExecutor(() => Fixtures.Settings(), _api, new ListCache(), _log, () => new PermissionLoad(_rules.Clone(), false), approvals: _gate)
            .ExecuteAsync("snow_order_item", Args.Of(args), "Claude Code", TestContext.Current.CancellationToken);

    private void Rule(Access order) => _rules.Set(Level.Item, Fixtures.Laptop, new LevelRule(null, order));

    [Fact]
    public async Task Default_refuses()
    {
        var r = await Order(Valid);
        Assert.True(r.IsError);
        Assert.Equal("Ordering Standard Laptop is blocked in Snow MCP Manager (Blocked, default).", r.Text);
        Assert.Empty(_api.Posts);
        var record = _log.Records.Single();
        Assert.Equal((ToolResult.Blocked, "Blocked, default", false, null), (record.Result, record.Rule, record.Asked, record.Request));
        Assert.Equal(Fixtures.Laptop, record.SysId);
    }

    [Fact]
    public async Task Allowed_orders_once()
    {
        Rule(Access.Allowed);
        var r = await Order(Valid);
        Assert.False(r.IsError, r.Text);
        var json = JsonNode.Parse(r.Text)!;
        Assert.Equal("REQ0010001", (string?)json["number"]);
        Assert.Equal("https://snow.example.local/sp?id=ticket&table=sc_request&sys_id=f0000000000000000000000000000001", (string?)json["url"]);
        Assert.Equal("not needed", (string?)json["approval"]);
        Assert.Equal("Approvals in ServiceNow may still be needed.", (string?)json["note"]);
        Assert.Equal("Standard Laptop", (string?)json["item"]!["name"]);
        var post = Assert.Single(_api.Posts);
        Assert.Contains("\"model\":\"14\"", post.Body, StringComparison.Ordinal);
        Assert.Empty(((FakeGate)_gate!).Requests);
        var record = _log.Records.Single();
        Assert.Equal((ToolResult.Ordered, "Allowed, set on the item", false), (record.Result, record.Rule, record.Asked));
        Assert.Equal(("REQ0010001", "f0000000000000000000000000000001", Fixtures.Laptop), (record.Request, record.RequestSysId, record.SysId));
    }

    [Fact]
    public async Task Ask_approved_orders_with_request_fields()
    {
        Rule(Access.Ask);
        var r = await Order(Valid);
        Assert.False(r.IsError, r.Text);
        Assert.Equal("approved in Snow MCP Manager", (string?)JsonNode.Parse(r.Text)!["approval"]);
        Assert.Single(_api.Posts);
        var request = Assert.Single(((FakeGate)_gate!).Requests);
        Assert.Equal("Claude Code", request.Client);
        Assert.Equal("Standard Laptop", request.ItemName);
        Assert.Equal("Max Muster", request.Person);
        Assert.Equal("Ask, set on the item", request.Rule);
        Assert.Equal("$1,200.00", request.Price);
        Assert.Equal($"https://snow.example.local/sp?id=sc_cat_item&sys_id={Fixtures.Laptop}", request.ItemUrl);
        Assert.Equal(
            [new FormValue("Requested for", "Max Muster"), new FormValue("Model", "14 inch"), new FormValue("Comments", "Projekt Phoenix")],
            request.Values);
        var record = _log.Records.Single();
        Assert.Equal((ToolResult.Ordered, true, "Ask, set on the item", "REQ0010001"), (record.Result, record.Asked, record.Rule, record.Request));
        Assert.Equal("f0000000000000000000000000000001", record.RequestSysId);
        Assert.Null(record.Error);
    }

    [Theory]
    [InlineData(ApprovalOutcome.Denied, "Denied by the user.", ToolResult.Denied, true)]
    [InlineData(ApprovalOutcome.TimedOut, "No answer – denied after 2 minutes.", ToolResult.TimedOut, true)]
    [InlineData(ApprovalOutcome.ManagerUnavailable, "Snow MCP Manager is not running – approval not possible.", ToolResult.Error, false)]
    public async Task Ask_not_approved_orders_nothing(ApprovalOutcome outcome, string text, ToolResult result, bool asked)
    {
        Rule(Access.Ask);
        _gate = new FakeGate(outcome);
        var r = await Order(Valid);
        Assert.True(r.IsError);
        Assert.Equal(text, r.Text);
        Assert.Empty(_api.Posts);
        var record = _log.Records.Single();
        Assert.Equal((result, asked, "Ask, set on the item", text), (record.Result, record.Asked, record.Rule, record.Error));
        Assert.Null(record.Request);
    }

    [Fact]
    public async Task Ask_without_gate_is_refused()
    {
        Rule(Access.Ask);
        _gate = null;
        Assert.Equal(ApprovalTexts.NoManager, (await Order(Valid)).Text);
    }

    [Fact]
    public async Task Person_is_you_without_requested_for()
    {
        var detail = Fixtures.Read("item-detail.json").Replace("\"type\":31,\"mandatory\":true", "\"type\":6,\"mandatory\":false", StringComparison.Ordinal);
        _api.On($"/api/sn_sc/servicecatalog/items/{Fixtures.Laptop}", detail);
        Rule(Access.Ask);
        await Order(new { sys_id = Fixtures.Laptop, variables = new { model = "16" } });
        Assert.Equal("you", Assert.Single(((FakeGate)_gate!).Requests).Person);
    }

    [Fact]
    public async Task Bad_variables_open_no_window_and_order_nothing()
    {
        Rule(Access.Ask);
        var r = await Order(new { sys_id = Fixtures.Laptop, variables = new { model = "15", colour = "red" } });
        Assert.Equal(
            "Variables not valid: requested_for (Requested for) is mandatory. model: \"15\" is not one of 14, 16. colour is not a variable of this item.",
            r.Text);
        Assert.Empty(((FakeGate)_gate!).Requests);
        Assert.Empty(_api.Posts);
        Assert.Equal(ToolResult.Refused, _log.Records.Single().Result);
        Assert.False(_log.Records.Single().Asked);
    }

    [Fact]
    public async Task Read_blocked_reads_as_not_found()
    {
        _rules.Set(Level.Item, Fixtures.Laptop, new LevelRule(Access.Blocked, Access.Allowed));
        Assert.Equal($"Catalog item {Fixtures.Laptop} not found or not visible to you.", (await Order(Valid)).Text);
        Assert.Empty(_api.Posts);
    }

    [Fact]
    public async Task Lost_answer_is_not_repeated()
    {
        Rule(Access.Allowed);
        _api.PostFailure = new OrderOutcomeUnknownException("gone");
        var r = await Order(Valid);
        Assert.Equal(
            "No answer from the session service. The order may have been placed – check snow_list_my_requests before ordering again.",
            r.Text);
        Assert.Single(_api.Posts);
        Assert.Equal(ToolResult.Error, _log.Records.Single().Result);
    }

    [Fact]
    public async Task ServiceNow_refusal_passed_on()
    {
        Rule(Access.Allowed);
        _api.On("POST /api/sn_sc/servicecatalog/items/", "order-now-400.json", 400);
        Assert.Equal("ServiceNow refused the order (HTTP 400): Mandatory variable missing", (await Order(Valid)).Text);
        Assert.Equal(ToolResult.Refused, _log.Records.Single().Result);
    }

    [Fact]
    public async Task Mandatory_attachment_cannot_be_ordered_here()
    {
        var detail = Fixtures.Read("item-detail.json").Replace("\"type\":2,\"mandatory\":false", "\"type\":33,\"mandatory\":true", StringComparison.Ordinal);
        _api.On($"/api/sn_sc/servicecatalog/items/{Fixtures.Laptop}", detail);
        Rule(Access.Allowed);
        Assert.Equal(
            $"Standard Laptop cannot be ordered here: it needs an attachment. Order it in ServiceNow: https://snow.example.local/sp?id=sc_cat_item&sys_id={Fixtures.Laptop}",
            (await Order(new { sys_id = Fixtures.Laptop, variables = new { requested_for = Max, model = "14" } })).Text);
        Assert.Equal(ToolResult.Refused, _log.Records.Single().Result);
    }

    [Fact]
    public async Task Variables_must_be_an_object() =>
        Assert.Equal("variables must be an object of variable names and values.", (await Order(new { sys_id = Fixtures.Laptop, variables = "model=14" })).Text);

    [Fact]
    public async Task Form_values_never_logged()
    {
        Rule(Access.Allowed);
        var dir = Directory.CreateTempSubdirectory("snowmcp-log-").FullName;
        try
        {
            var log = new FileToolLog(dir);
            var executor = new ToolExecutor(() => Fixtures.Settings(), _api, new ListCache(), log, () => new PermissionLoad(_rules.Clone(), false));
            await executor.ExecuteAsync("snow_order_item", Args.Of(Valid), "Claude Code", TestContext.Current.CancellationToken);
            var line = File.ReadAllText(Directory.GetFiles(dir).Single());
            Assert.StartsWith("calls-", Path.GetFileName(Directory.GetFiles(dir).Single()), StringComparison.Ordinal);
            Assert.Contains("\"result\":\"ordered\"", line, StringComparison.Ordinal);
            Assert.Contains("\"request\":\"REQ0010001\"", line, StringComparison.Ordinal);
            Assert.Contains("\"rule\":\"Allowed, set on the item\"", line, StringComparison.Ordinal);
            Assert.DoesNotContain("Projekt Phoenix", line, StringComparison.Ordinal);
            Assert.DoesNotContain(Max, line, StringComparison.Ordinal);
            Assert.DoesNotContain("Max Muster", line, StringComparison.Ordinal);
            Assert.DoesNotContain("Muster", line, StringComparison.Ordinal);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }

    [Fact]
    public void Catalog_path_from_the_tree()
    {
        var tree = new CatalogTree();
        tree.Add(new CatalogInfo(Fixtures.Catalog1, "Service Catalog", null));
        tree.Add(new CategoryInfo(Fixtures.Hardware, "Hardware", null, null, Fixtures.Catalog1, []));
        tree.Add(new CategoryInfo("d0000000000000000000000000000011", "Laptops", null, Fixtures.Hardware, Fixtures.Catalog1, []));
        var item = new ItemDetail(Fixtures.Laptop, "Standard Laptop", null, null, null, [], [new Ref("d0000000000000000000000000000011", "Laptops")], []);
        tree.Add(new ItemSummary(item.SysId, item.Name, null, item.Catalogs, item.Categories, null));
        Assert.Equal("Service Catalog / Hardware / Laptops", OrderTools.CatalogPath(tree, item));
        Assert.Equal("Place in the catalog unknown", OrderTools.CatalogPath(new CatalogTree(), item));
    }
}
