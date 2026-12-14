using System.Text.Json.Nodes;
using SnowMcp.Core.Permissions;
using SnowMcp.Core.Tools;

namespace SnowMcp.Tests;

public class CatalogPermissionToolTests
{
    private const string Laptops = "d0000000000000000000000000000011";
    private const string Dock = "e0000000000000000000000000000002";

    private readonly FakeSnowApi _api = Fixtures.Api()
        .On($"/api/sn_sc/servicecatalog/categories/{Laptops}", "{\"result\":{\"sys_id\":\"" + Laptops + "\",\"title\":\"Laptops\",\"parent\":{\"value\":\"" + Fixtures.Hardware + "\"},\"subcategories\":[]}}");

    private readonly PermissionSettings _rules = new();
    private bool _damaged;

    private ToolExecutor Executor() =>
        new(() => Fixtures.Settings(), _api, new ListCache(), new ListToolLog(), () => new PermissionLoad(_rules.Clone(), _damaged));

    private async Task<ToolCallResult> Raw(string tool, object args) =>
        await Executor().ExecuteAsync(tool, Args.Of(args), TestContext.Current.CancellationToken);

    private async Task<JsonObject> Call(string tool, object args)
    {
        var r = await Raw(tool, args);
        Assert.False(r.IsError, r.Text);
        return JsonNode.Parse(r.Text)!.AsObject();
    }

    private static List<string?> Names(JsonNode? items) => items!.AsArray().Select(i => (string?)i!["sys_id"]).ToList();

    [Fact]
    public async Task Blocked_item_is_not_in_search_and_paging_stays()
    {
        _rules.Set(Level.Item, Fixtures.Laptop, new LevelRule(Access.Blocked, null));
        var json = await Call("snow_search_items", new { query = "laptop", limit = 2 });
        Assert.Equal([Dock], Names(json["items"]));
        Assert.True((bool)json["more"]!);
        Assert.Equal(2, (int)json["next_offset"]!);
        Assert.DoesNotContain(Fixtures.Laptop, json.ToJsonString(), StringComparison.Ordinal);
    }

    [Fact]
    public async Task Blocked_item_reads_as_not_found()
    {
        _rules.Set(Level.Item, Fixtures.Laptop, new LevelRule(Access.Blocked, null));
        var r = await Raw("snow_get_item", new { sys_id = Fixtures.Laptop });
        Assert.True(r.IsError);
        Assert.Equal($"Catalog item {Fixtures.Laptop} not found or not visible to you.", r.Text);
    }

    [Fact]
    public async Task Blocked_category_is_left_out_of_the_first_level()
    {
        _rules.Set(Level.Category, Fixtures.Hardware, new LevelRule(Access.Blocked, null));
        var json = await Call("snow_list_categories", new { });
        var titles = json["catalogs"]![0]!["categories"]!.AsArray().Select(c => (string?)c!["title"]).ToList();
        Assert.Equal(["Software"], titles);
    }

    [Fact]
    public async Task Blocked_category_and_its_subcategories_cannot_be_browsed()
    {
        _rules.Set(Level.Category, Fixtures.Hardware, new LevelRule(Access.Blocked, null));
        var r = await Raw("snow_list_categories", new { category = Fixtures.Hardware });
        Assert.Equal($"Category {Fixtures.Hardware} not found or not visible to you.", r.Text);
        r = await Raw("snow_list_categories", new { category = Laptops });
        Assert.Equal($"Category {Laptops} not found or not visible to you.", r.Text);
    }

    [Fact]
    public async Task Blocked_subcategory_is_left_out_of_its_parent()
    {
        _rules.Set(Level.Category, Laptops, new LevelRule(Access.Blocked, null));
        var json = await Call("snow_list_categories", new { category = Fixtures.Hardware });
        Assert.Equal(["Monitors"], json["subcategories"]!.AsArray().Select(c => (string?)c!["title"]));
        // The items of the page sit in Laptops (their own category field) and so are hidden too.
        Assert.Empty(json["items"]!.AsArray());
    }

    [Fact]
    public async Task Blocked_catalog_is_hidden()
    {
        _rules.Set(Level.Catalog, Fixtures.Catalog1, new LevelRule(Access.Blocked, null));
        var json = await Call("snow_list_categories", new { });
        Assert.Single(json["catalogs"]!.AsArray());
        var r = await Raw("snow_list_categories", new { catalog = Fixtures.Catalog1 });
        Assert.Equal($"Catalog {Fixtures.Catalog1} not found or not visible to you.", r.Text);
    }

    [Fact]
    public async Task Without_category_read_rules_no_extra_calls()
    {
        _rules.Set(Level.Item, Dock, new LevelRule(null, Access.Ask));
        await Call("snow_search_items", new { query = "laptop" });
        Assert.Single(_api.Calls);
    }

    [Fact]
    public async Task Unknown_place_is_loaded_and_then_judged()
    {
        _rules.Set(Level.Category, "d0000000000000000000000000000041", new LevelRule(Access.Blocked, null));
        var json = await Call("snow_search_items", new { query = "laptop" });
        Assert.Equal(2, json["items"]!.AsArray().Count);
        Assert.Contains($"/api/sn_sc/servicecatalog/categories/{Laptops}", _api.Calls);
        Assert.Contains($"/api/sn_sc/servicecatalog/categories/{Fixtures.Hardware}", _api.Calls);
    }

    [Fact]
    public async Task Unplaceable_item_is_hidden_when_category_read_rules_exist()
    {
        var api = Fixtures.Api(); // no route for the Laptops category: it cannot be placed
        _rules.Set(Level.Category, "d0000000000000000000000000000041", new LevelRule(Access.Blocked, null));
        var executor = new ToolExecutor(() => Fixtures.Settings(), api, new ListCache(), new ListToolLog(), () => new PermissionLoad(_rules.Clone(), false));
        var r = await executor.ExecuteAsync("snow_search_items", Args.Of(new { query = "laptop" }), TestContext.Current.CancellationToken);
        Assert.Empty(JsonNode.Parse(r.Text)!["items"]!.AsArray());
    }

    [Fact]
    public async Task Damaged_rules_block_every_call()
    {
        _damaged = true;
        var r = await Raw("snow_search_items", new { query = "laptop" });
        Assert.True(r.IsError);
        Assert.Equal(@"The permissions file %APPDATA%\SnowMcp\permissions.json is damaged. Open Snow MCP Manager to fix it.", r.Text);
        Assert.Empty(_api.Calls);
    }

    [Fact]
    public void People_lookup_setting_hides_only_snow_find_user()
    {
        Assert.Contains(Executor().VisibleTools(), t => t.Name == "snow_find_user");
        _rules.PeopleLookup = Access.Blocked;
        _rules.Approvals = Access.Blocked;
        var visible = Executor().VisibleTools().Select(t => t.Name).ToList();
        Assert.Equal(6, visible.Count);
        Assert.DoesNotContain("snow_find_user", visible);
    }
}
