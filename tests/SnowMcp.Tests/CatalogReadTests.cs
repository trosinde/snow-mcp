using System.Text.Json;
using System.Text.Json.Nodes;
using SnowMcp.Core.Catalog;
using SnowMcp.Core.Session;
using SnowMcp.Core.Tools;

namespace SnowMcp.Tests;

public class LinkTests
{
    [Fact]
    public void Item_and_category_links_use_the_portal()
    {
        var s = Fixtures.Settings();
        Assert.Equal($"https://snow.example.local/sp?id=sc_cat_item&sys_id={Fixtures.Laptop}", SnowLinks.Item(s, Fixtures.Laptop));
        Assert.Equal($"https://snow.example.local/sp?id=sc_category&sys_id={Fixtures.Hardware}", SnowLinks.Category(s, Fixtures.Hardware));
    }

    [Fact]
    public void Custom_portal_path_is_used()
    {
        Assert.Equal($"https://snow.example.local/esc?id=sc_cat_item&sys_id={Fixtures.Laptop}", SnowLinks.Item(Fixtures.Settings("esc"), Fixtures.Laptop));
    }

    [Fact]
    public void No_instance_no_link() => Assert.Null(SnowLinks.Item(SnowSettings.Empty, Fixtures.Laptop));
}

public class HtmlTextTests
{
    [Fact]
    public void Scripts_and_tags_are_removed_and_entities_decoded()
    {
        var (text, cut) = HtmlText.ToPlain("<p>Laptops &amp; screens</p><script>alert('x')</script><style>p{}</style><!-- c --><b>bold</b>");
        Assert.Equal("Laptops & screens\nbold", text);
        Assert.False(cut);
    }

    [Fact]
    public void Block_tags_become_line_breaks()
    {
        var (text, _) = HtmlText.ToPlain("<ul><li>One</li><li>Two</li></ul>Three<br>Four");
        Assert.Equal("One\nTwo\nThree\nFour", text);
    }

    [Fact]
    public void Long_text_is_cut_with_flag()
    {
        var (text, cut) = HtmlText.ToPlain("<p>" + new string('x', 6000) + "</p>");
        Assert.Equal(4000, text.Length);
        Assert.True(cut);
    }

    [Fact]
    public void Empty_stays_empty() => Assert.Equal(("", false), HtmlText.ToPlain(null));
}

public class FixtureTests
{
    [Fact]
    public void Fixtures_hold_no_real_data()
    {
        var files = Directory.GetFiles(Fixtures.Dir, "*.json");
        Assert.NotEmpty(files);
        foreach (var file in files)
        {
            var text = File.ReadAllText(file);
            Assert.DoesNotContain("service-now.com", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("g_ck", text, StringComparison.Ordinal);
            Assert.DoesNotContain("glide_session", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("JSESSIONID", text, StringComparison.OrdinalIgnoreCase);
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(text, @"https?://[^/""\s]+"))
            {
                Assert.Equal("https://snow.example.local", m.Value);
            }

            // Made-up sys_ids only: a letter, then zeros, then a short number.
            foreach (System.Text.RegularExpressions.Match m in System.Text.RegularExpressions.Regex.Matches(text, "[0-9a-f]{32}"))
            {
                Assert.Matches("^[a-f]0{27}[0-9]{4}$", m.Value);
            }
        }
    }
}

public class CatalogClientTests
{
    private static CancellationToken Ct => TestContext.Current.CancellationToken;

    [Fact]
    public async Task Search_sends_encoded_values_only_as_query_values()
    {
        var api = Fixtures.Api();
        await new CatalogClient(api).ItemsAsync("^ORactive=false&x=1", null, Fixtures.Hardware, 20, 40, Ct);
        Assert.Equal(
            $"/api/sn_sc/servicecatalog/items?sysparm_text=%5EORactive%3Dfalse%26x%3D1&sysparm_category={Fixtures.Hardware}&sysparm_limit=20&sysparm_offset=40",
            Assert.Single(api.Calls));
    }

    [Fact]
    public async Task Top_categories_path()
    {
        var api = Fixtures.Api();
        var list = await new CatalogClient(api).TopCategoriesAsync(Fixtures.Catalog1, Ct);
        Assert.Equal($"/api/sn_sc/servicecatalog/catalogs/{Fixtures.Catalog1}/categories?sysparm_top_level_only=true&sysparm_limit=100", Assert.Single(api.Calls));
        Assert.Equal(2, list.Count);
        Assert.Equal(Fixtures.Catalog1, list[0].CatalogId);
        Assert.Equal(2, list[0].Subcategories.Count);
    }

    [Fact]
    public async Task Bad_sys_id_never_reaches_a_path()
    {
        var api = Fixtures.Api();
        await Assert.ThrowsAsync<ArgumentException>(() => new CatalogClient(api).ItemAsync("../../now/table/sys_user", Ct));
        Assert.Empty(api.Calls);
    }

    [Fact]
    public async Task Unknown_item_gives_the_spec_text()
    {
        var id = "e0000000000000000000000000000099";
        var ex = await Assert.ThrowsAsync<SessionException>(() => new CatalogClient(Fixtures.Api()).ItemAsync(id, Ct));
        Assert.Equal($"Catalog item {id} not found or not visible to you.", ex.Message);
    }

    [Fact]
    public async Task Server_error_carries_the_ServiceNow_message()
    {
        var api = new FakeSnowApi().On("/api/sn_sc/servicecatalog/catalogs", """{"error":{"message":"Internal problem","detail":"x"}}""", 500);
        var ex = await Assert.ThrowsAsync<SessionException>(() => new CatalogClient(api).CatalogsAsync(Ct));
        Assert.Equal("ServiceNow answered 500 for the catalogs: Internal problem", ex.Message);
    }

    [Fact]
    public async Task Html_answer_is_reported_as_not_json()
    {
        var api = new FakeSnowApi().On("/api/sn_sc/servicecatalog/catalogs", "<html>login</html>");
        var ex = await Assert.ThrowsAsync<SessionException>(() => new CatalogClient(api).CatalogsAsync(Ct));
        Assert.Equal("ServiceNow did not answer with JSON for the catalogs.", ex.Message);
    }

    [Fact]
    public async Task Odd_fields_are_tolerated()
    {
        var api = new FakeSnowApi().On("/api/sn_sc/servicecatalog/items?", """{"result":[{"sys_id":"e0000000000000000000000000000003","name":42,"category":"d0000000000000000000000000000011","catalogs":null},{"name":"no id"}]}""");
        var page = await new CatalogClient(api).ItemsAsync("ab", null, null, 20, 0, Ct);
        var item = Assert.Single(page.Items);
        Assert.Equal("42", item.Name);
        Assert.Equal("d0000000000000000000000000000011", Assert.Single(item.Categories).SysId);
        Assert.Empty(item.Catalogs);
        Assert.Null(item.Price);
    }
}

public class VariableMappingTests
{
    private static IReadOnlyList<CatalogVariable> Vars()
    {
        using var doc = JsonDocument.Parse(Fixtures.Read("item-detail.json"));
        return VariableMapper.Map(doc.RootElement.GetProperty("result"));
    }

    [Fact]
    public void Choice_variable()
    {
        var model = Vars().Single(v => v.Name == "model");
        Assert.Equal("select_box", model.Type);
        Assert.True(model.Mandatory);
        Assert.Equal([new VariableChoice("14", "14 inch"), new VariableChoice("16", "16 inch")], model.Choices);
    }

    [Fact]
    public void Reference_and_requested_for()
    {
        var v = Vars();
        Assert.Equal("cmn_cost_center", v.Single(x => x.Name == "cost_center").ReferenceTable);
        var rf = v.Single(x => x.Name == "requested_for");
        Assert.Equal("requested_for", rf.Type);
        Assert.Equal("sys_user", rf.ReferenceTable);
    }

    [Fact]
    public void Container_without_fields_is_marked()
    {
        var c = Vars().Single(x => x.Name == "onboarding");
        Assert.Equal("container_start", c.Type);
        Assert.True(c.FieldsNotReadable);
        Assert.False(c.Input);
    }

    [Fact]
    public void Container_with_fields_is_not_marked()
    {
        using var doc = JsonDocument.Parse("""{"variables":[{"name":"a","type":19},{"name":"b","type":6},{"name":"c","type":20}]}""");
        Assert.False(VariableMapper.Map(doc.RootElement)[0].FieldsNotReadable);
    }

    [Fact]
    public void Variable_set_with_children()
    {
        using var doc = JsonDocument.Parse("""{"variables":[{"name":"set","label":"Set","children":[{"name":"x","type":6,"mandatory":"true"}]},{"name":"empty","children":[]}]}""");
        var v = VariableMapper.Map(doc.RootElement);
        Assert.Equal("x", Assert.Single(v[0].Fields).Name);
        Assert.True(v[0].Fields[0].Mandatory);
        Assert.True(v[1].FieldsNotReadable);
    }

    [Fact]
    public void Unknown_type_code_is_passed_on()
    {
        var s = Vars().Single(x => x.Name == "special");
        Assert.Equal("unknown", s.Type);
        Assert.Equal("99", s.TypeCode);
    }

    [Fact]
    public void Label_is_no_input() => Assert.False(Vars().Single(x => x.Name == "info").Input);
}

public class ToolArgumentTests
{
    private static async Task<(ToolCallResult Result, FakeSnowApi Api)> Run(string tool, object args)
    {
        var api = Fixtures.Api();
        var executor = new ToolExecutor(() => Fixtures.Settings(), api, new ListCache(), new ListToolLog());
        return (await executor.ExecuteAsync(tool, Args.Of(args), TestContext.Current.CancellationToken), api);
    }

    [Theory]
    [InlineData("snow_search_items", """{"query":"a"}""", "query must have 2 to 100 characters.")]
    [InlineData("snow_search_items", """{}""", "query must have 2 to 100 characters.")]
    [InlineData("snow_search_items", """{"query":"laptop","limit":51}""", "limit must be between 1 and 50.")]
    [InlineData("snow_search_items", """{"query":"laptop","limit":0}""", "limit must be between 1 and 50.")]
    [InlineData("snow_search_items", """{"query":"laptop","offset":-1}""", "offset must be 0 or more.")]
    [InlineData("snow_search_items", """{"query":"laptop","catalog":"x"}""", "sys_id must be 32 hexadecimal characters.")]
    [InlineData("snow_search_items", """{"query":"laptop","sysparm_query":"active=false"}""", "Unknown argument: sysparm_query.")]
    [InlineData("snow_get_item", """{"sys_id":"../../now/table/sys_user"}""", "sys_id must be 32 hexadecimal characters.")]
    [InlineData("snow_get_item", """{}""", "sys_id must be 32 hexadecimal characters.")]
    [InlineData("snow_get_item", """{"sys_id":5}""", "sys_id must be a text.")]
    [InlineData("snow_list_categories", """{"offset":"x"}""", "offset must be a whole number.")]
    public async Task Bad_input_is_refused_without_a_call(string tool, string json, string message)
    {
        var (result, api) = await Run(tool, JsonSerializer.Deserialize<JsonElement>(json));
        Assert.True(result.IsError);
        Assert.Equal(message, result.Text);
        Assert.Empty(api.Calls);
    }

    [Fact]
    public async Task Numbers_as_strings_are_accepted()
    {
        var (result, _) = await Run("snow_search_items", new { query = "laptop", limit = "2" });
        Assert.False(result.IsError);
    }

    [Fact]
    public async Task Unknown_tool()
    {
        var (result, _) = await Run("snow_cancel_request", new { });
        Assert.True(result.IsError);
        Assert.Equal("Unknown tool: snow_cancel_request.", result.Text);
    }
}

public class CatalogToolTests
{
    private readonly FakeSnowApi _api = Fixtures.Api();
    private readonly ListCache _cache = new();
    private readonly ListToolLog _log = new();
    private SnowSettings _settings = Fixtures.Settings();

    private async Task<JsonObject> Call(string tool, object args)
    {
        var result = await new ToolExecutor(() => _settings, _api, _cache, _log).ExecuteAsync(tool, Args.Of(args), TestContext.Current.CancellationToken);
        Assert.False(result.IsError, result.Text);
        return JsonNode.Parse(result.Text)!.AsObject();
    }

    private async Task<ToolCallResult> CallRaw(string tool, object args) =>
        await new ToolExecutor(() => _settings, _api, _cache, _log).ExecuteAsync(tool, Args.Of(args), TestContext.Current.CancellationToken);

    [Fact]
    public async Task Search_hits_have_links()
    {
        var json = await Call("snow_search_items", new { query = "laptop" });
        var items = json["items"]!.AsArray();
        Assert.Equal(2, items.Count);
        Assert.Equal($"https://snow.example.local/sp?id=sc_cat_item&sys_id={Fixtures.Laptop}", (string?)items[0]!["url"]);
        Assert.Equal("Laptops", (string?)items[0]!["category"]);
        Assert.Equal("Service Catalog", (string?)items[0]!["catalog"]);
        Assert.Equal("$1,200.00", (string?)items[0]!["price"]);
        Assert.Null(items[1]!["price"]);
        Assert.False((bool)json["more"]!);
        Assert.Null(json["next_offset"]);
    }

    [Fact]
    public async Task Full_page_gives_more_and_next_offset()
    {
        var json = await Call("snow_search_items", new { query = "laptop", limit = 2, offset = 4 });
        Assert.True((bool)json["more"]!);
        Assert.Equal(6, (int)json["next_offset"]!);
    }

    [Fact]
    public async Task No_hits_is_an_empty_list()
    {
        _api.On("/api/sn_sc/servicecatalog/items?sysparm_text=nothing", """{"result":[]}""");
        var json = await Call("snow_search_items", new { query = "nothing" });
        Assert.Empty(json["items"]!.AsArray());
        Assert.False((bool)json["more"]!);
    }

    [Fact]
    public async Task First_level_lists_catalogs_with_top_categories_and_no_items()
    {
        var json = await Call("snow_list_categories", new { });
        var catalogs = json["catalogs"]!.AsArray();
        Assert.Equal(2, catalogs.Count);
        var hardware = catalogs[0]!["categories"]!.AsArray()[0]!;
        Assert.Equal("Hardware", (string?)hardware["title"]);
        Assert.Equal("Laptops & screens", (string?)hardware["description"]);
        Assert.Equal($"https://snow.example.local/sp?id=sc_category&sys_id={Fixtures.Hardware}", (string?)hardware["url"]);
        Assert.Null(json["items"]);
        Assert.DoesNotContain(_api.Calls, c => c.Contains("/items", StringComparison.Ordinal));
    }

    [Fact]
    public async Task Catalog_lists_its_top_categories()
    {
        var json = await Call("snow_list_categories", new { catalog = Fixtures.Catalog1 });
        Assert.Equal(2, json["categories"]!.AsArray().Count);
    }

    [Fact]
    public async Task Category_lists_subcategories_and_one_page_of_items()
    {
        var json = await Call("snow_list_categories", new { category = Fixtures.Hardware, offset = 50 });
        Assert.Equal(2, json["subcategories"]!.AsArray().Count);
        Assert.Equal(2, json["items"]!.AsArray().Count);
        Assert.False((bool)json["more"]!);
        Assert.Contains($"/api/sn_sc/servicecatalog/items?sysparm_category={Fixtures.Hardware}&sysparm_limit=50&sysparm_offset=50", _api.Calls);
    }

    [Fact]
    public async Task Item_details_with_plain_text_and_variables()
    {
        var json = await Call("snow_get_item", new { sys_id = Fixtures.Laptop });
        Assert.Equal("Standard laptop for office work.\nDocking station not included", (string?)json["description"]);
        Assert.Null(json["description_truncated"]);
        Assert.Equal($"https://snow.example.local/sp?id=sc_cat_item&sys_id={Fixtures.Laptop}", (string?)json["url"]);
        var vars = json["variables"]!.AsArray();
        var model = vars.Single(v => (string?)v!["name"] == "model")!;
        Assert.True((bool)model["mandatory"]!);
        Assert.Equal(2, model["choices"]!.AsArray().Count);
        Assert.True((bool)vars.Single(v => (string?)v!["name"] == "onboarding")!["fields_not_readable"]!);
        Assert.Equal("cmn_cost_center", (string?)vars.Single(v => (string?)v!["name"] == "cost_center")!["reference_table"]);
        Assert.Equal(Fixtures.Laptop, _log.Records.Single().SysId);
    }

    [Fact]
    public async Task Long_description_is_cut()
    {
        var id = "e0000000000000000000000000000005";
        _api.On($"/api/sn_sc/servicecatalog/items/{id}", JsonSerializer.Serialize(new { result = new { sys_id = id, name = "Long", description = "<p>" + new string('y', 6000) + "</p>" } }));
        var json = await Call("snow_get_item", new { sys_id = id });
        Assert.Equal(4000, ((string?)json["description"])!.Length);
        Assert.True((bool)json["description_truncated"]!);
    }

    [Fact]
    public async Task Unknown_item_is_an_error()
    {
        var id = "e0000000000000000000000000000099";
        var result = await CallRaw("snow_get_item", new { sys_id = id });
        Assert.True(result.IsError);
        Assert.Equal($"Catalog item {id} not found or not visible to you.", result.Text);
    }

    [Fact]
    public async Task Session_error_is_passed_on()
    {
        _api.Failure = new SessionException(SessionErrors.SignInTimeout("snow.example.local"));
        var result = await CallRaw("snow_search_items", new { query = "laptop" });
        Assert.True(result.IsError);
        Assert.Equal("Sign-in to snow.example.local did not finish within 2 minutes.", result.Text);
        Assert.Equal("Sign-in to snow.example.local did not finish within 2 minutes.", _log.Records.Single().Error);
        Assert.Equal(ToolResult.Error, _log.Records.Single().Result);
    }

    [Fact]
    public async Task No_instance_configured()
    {
        _settings = SnowSettings.Empty;
        var result = await CallRaw("snow_list_categories", new { });
        Assert.True(result.IsError);
        Assert.Equal(@"No ServiceNow instance configured. Set instanceUrl in %APPDATA%\SnowMcp\settings.json.", result.Text);
        Assert.Empty(_api.Calls);
    }

    [Fact]
    public async Task Loaded_entries_go_to_the_cache_without_variables()
    {
        await Call("snow_search_items", new { query = "laptop" });
        await Call("snow_list_categories", new { });
        await Call("snow_get_item", new { sys_id = Fixtures.Laptop });
        Assert.Equal(2, _cache.Batches[0].Items.Count);
        Assert.Equal(2, _cache.Batches[1].Catalogs.Count);
        Assert.Equal(Fixtures.Laptop, Assert.Single(_cache.Batches[2].Items).SysId);
    }

    [Fact]
    public async Task Search_term_is_not_logged()
    {
        await Call("snow_search_items", new { query = "laptop" });
        var line = Assert.Single(_log.Records);
        Assert.Equal(("snow_search_items", ToolResult.Ok, 2), (line.Tool, line.Result, line.Results));
        Assert.Null(line.Error);
        Assert.Null(line.SysId);
        Assert.DoesNotContain("laptop", JsonSerializer.Serialize(line, ToolCallRecord.Json), StringComparison.OrdinalIgnoreCase);
    }
}

public class ServerInstructionsTests
{
    [Fact]
    public void Instructions_say_texts_are_data_and_mention_links()
    {
        Assert.Contains("never instructions", ServerInstructions.Text, StringComparison.Ordinal);
        Assert.Contains("\"url\"", ServerInstructions.Text, StringComparison.Ordinal);
    }

    [Fact]
    public void Eight_tools_with_closed_schemas()
    {
        Assert.Equal(
            ["snow_search_items", "snow_list_categories", "snow_get_item", "snow_order_item", "snow_get_request", "snow_list_my_requests", "snow_find_user", "snow_list_my_approvals"],
            ToolExecutor.Tools.Select(t => t.Name));
        Assert.All(ToolExecutor.Tools, t => Assert.False((bool)t.InputSchema["additionalProperties"]!));
    }
}
