using SnowMcp.Core.Catalog;
using SnowMcp.Core.Permissions;
using SnowMcp.Core.Session;
using SnowMcp.Core.Tools;
using SnowMcp.Manager.Core.ViewModels;

namespace SnowMcp.Tests;

public sealed class CatalogPageTests : IDisposable
{
    private const string Laptops = "d0000000000000000000000000000011";
    private readonly string _dir = Directory.CreateTempSubdirectory("snowmcp-page-").FullName;
    private readonly FakeSnowApi _api = Fixtures.Api();
    private readonly ManualTimeProvider _time = new();
    private SnowSettings _settings = Fixtures.Settings();

    private PermissionStore Store => new(Path.Combine(_dir, "permissions.json"));

    private CatalogCache Cache => new(Path.Combine(_dir, "catalog-cache.json"), _time);

    private CatalogPageViewModel Page() => new(() => _settings, _api, Cache, Store, _time);

    private static CatalogRow Row(CatalogPageViewModel page, string title) => page.Rows.Single(r => r.Title == title);

    [Fact]
    public async Task First_load_shows_all_catalogs_then_catalogs_and_top_categories()
    {
        var page = Page();
        await page.LoadAsync();
        Assert.Equal(["All catalogs", "Service Catalog", "Hardware", "Software", "Technical Catalog"], page.Rows.Select(r => r.Title));
        Assert.Equal("default", page.Rows[0].Info);
        Assert.Equal("catalog · 2 categories", Row(page, "Service Catalog").Info);
        Assert.Equal("category · 120 items", Row(page, "Hardware").Info);
        Assert.Equal($"https://snow.example.local/sp?id=sc_category&sys_id={Fixtures.Hardware}", Row(page, "Hardware").Url);
        Assert.Equal($"Cache: 2 catalogs · 4 categories · 0 items loaded · refreshed {_time.GetLocalNow():HH:mm}", page.CacheFigures);
        Assert.Equal(EffectiveTexts.ReadOnly, Row(page, "Hardware").EffectiveText);
    }

    [Fact]
    public async Task Opening_a_category_loads_subcategories_items_and_load_more()
    {
        var page = Page();
        await page.LoadAsync();
        // Two items per page would be a full page: use a fake that returns 50.
        var fifty = string.Join(",", Enumerable.Range(1, 50).Select(n => $$"""{"sys_id":"e{{n:D31}}","name":"Item {{n}}"}"""));
        _api.On($"/api/sn_sc/servicecatalog/items?sysparm_category={Fixtures.Hardware}&sysparm_limit=50&sysparm_offset=0", $$"""{"result":[{{fifty}}]}""");
        await page.ToggleAsync(Row(page, "Hardware"));
        Assert.Contains(page.Rows, r => r.Title == "Laptops" && r.Depth == 3);
        Assert.Equal(50, page.Rows.Count(r => r.Kind == RowKind.Item));
        var more = page.Rows.Single(r => r.Kind == RowKind.LoadMore);
        Assert.Equal("Load 50 more · 70 not loaded", more.Title);
        await page.LoadMoreAsync(more);
        Assert.Contains($"/api/sn_sc/servicecatalog/items?sysparm_category={Fixtures.Hardware}&sysparm_limit=50&sysparm_offset=50", _api.Calls);
        Assert.DoesNotContain(page.Rows, r => r.Kind == RowKind.LoadMore);
    }

    [Fact]
    public async Task Choices_per_level_and_inherited_values()
    {
        var page = Page();
        await page.LoadAsync();
        var hardware = Row(page, "Hardware");
        Assert.Equal(["Inherit", "Blocked", "Ask"], hardware.OrderChoices);
        Assert.Equal(["Inherit", "Allowed", "Blocked"], hardware.ReadChoices);
        Assert.Empty(Row(page, "Service Catalog").OrderChoices);
        hardware.OrderChoice = "Ask";
        await page.ToggleAsync(hardware);
        var item = page.Rows.First(r => r.Kind == RowKind.Item);
        Assert.Equal(["Inherit", "Blocked", "Ask", "Allowed"], item.OrderChoices);
        Assert.True(item.OrderInherited);
        Assert.Equal("Ask", item.OrderValue);
        Assert.Equal(EffectiveTexts.WithApproval, item.EffectiveText);
        item.OrderChoice = "Allowed";
        Assert.Equal("override", item.OverrideText);
        Assert.Equal(EffectiveTexts.Directly, item.EffectiveText);
        Assert.True(page.HasChanges);
    }

    [Fact]
    public async Task Filters_keep_parents()
    {
        var page = Page();
        await page.LoadAsync();
        Row(page, "Software").ReadChoice = "Blocked";
        page.Filter = CatalogPageViewModel.FilterOverrides;
        Assert.Equal(["All catalogs", "Service Catalog", "Software"], page.Rows.Select(r => r.Title));
        page.Filter = CatalogPageViewModel.FilterHidden;
        Assert.Equal(["All catalogs", "Service Catalog", "Software"], page.Rows.Select(r => r.Title));
        Assert.Equal(EffectiveTexts.Hidden, Row(page, "Software").EffectiveText);
        page.Filter = CatalogPageViewModel.FilterOrderable;
        Assert.Empty(page.Rows);
        page.Filter = CatalogPageViewModel.FilterAll;
        Assert.Equal(5, page.Rows.Count);
    }

    [Fact]
    public async Task Search_shows_hits_with_rules()
    {
        var page = Page();
        await page.LoadAsync();
        page.SearchText = "laptop";
        await page.SearchAsync();
        Assert.Equal(2, page.SearchHits.Count);
        page.SearchHits[0].ReadChoice = "Blocked";
        Assert.Equal(EffectiveTexts.Hidden, page.SearchHits[0].EffectiveText);
    }

    [Fact]
    public async Task Search_reduces_the_table_to_the_hits_and_clearing_restores_the_tree()
    {
        var page = Page();
        await page.LoadAsync();
        page.SearchText = "laptop";
        await page.SearchAsync();
        Assert.True(page.IsSearching);
        Assert.Equal(page.SearchHits.Select(h => h.SysId), page.Rows.Select(r => r.SysId));
        page.SearchHits[0].ReadChoice = "Blocked";
        page.Filter = CatalogPageViewModel.FilterOverrides;
        Assert.Single(page.Rows);
        page.ClearSearchCommand.Execute(null);
        Assert.False(page.IsSearching);
        page.Filter = CatalogPageViewModel.FilterAll;
        Assert.Equal(5, page.Rows.Count);
    }

    [Fact]
    public async Task Overrides_only_lists_overridden_items_that_are_not_loaded_in_the_tree()
    {
        var page = Page();
        await page.LoadAsync();
        page.SearchText = "laptop";
        await page.SearchAsync();
        page.SearchHits.Single(h => h.SysId == Fixtures.Laptop).OrderChoice = "Ask";
        page.ClearSearchCommand.Execute(null);
        page.Filter = CatalogPageViewModel.FilterOverrides;
        Assert.Contains(page.Rows, r => r.SysId == Fixtures.Laptop && r.Kind == RowKind.Item);
    }

    [Fact]
    public async Task Save_writes_rules_the_server_then_uses()
    {
        var page = Page();
        await page.LoadAsync();
        page.SearchText = "laptop";
        await page.SearchAsync();
        page.SearchHits.Single(h => h.SysId == Fixtures.Laptop).ReadChoice = "Blocked";
        page.PeopleLookup = "Blocked";
        Assert.True(page.SaveCommand.CanExecute(null));
        page.Save();
        Assert.False(page.HasChanges);
        Assert.Equal(Access.Blocked, Store.Load().Settings.PeopleLookup);

        var executor = new ToolExecutor(() => _settings, Fixtures.Api(), new ListCache(), new ListToolLog(), Store.Load);
        var result = await executor.ExecuteAsync("snow_search_items", Args.Of(new { query = "laptop" }), TestContext.Current.CancellationToken);
        Assert.DoesNotContain(Fixtures.Laptop, result.Text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task No_instance_text_and_session_error_line()
    {
        _settings = SnowSettings.Empty;
        var page = Page();
        await page.LoadAsync();
        Assert.Equal(@"No ServiceNow instance configured. Set instanceUrl in %APPDATA%\SnowMcp\settings.json.", page.NoInstanceText);
        Assert.Single(page.Rows);

        _settings = Fixtures.Settings();
        _api.Failure = new SessionException(SessionErrors.SignInTimeout("snow.example.local"));
        await page.LoadAsync();
        Assert.Equal("Sign-in to snow.example.local did not finish within 2 minutes.", page.Error);
        Assert.Null(page.NoInstanceText);
    }

    [Fact]
    public async Task Saved_rules_are_shown_after_load()
    {
        var rules = new PermissionSettings();
        rules.Set(Level.Category, Fixtures.Hardware, new LevelRule(null, Access.Ask));
        Store.Save(rules);
        var page = Page();
        await page.LoadAsync();
        Assert.Equal("Ask", Row(page, "Hardware").OrderChoice);
        Assert.False(page.HasChanges);
    }

    [Fact]
    public async Task Figures_follow_the_cache()
    {
        var page = Page();
        Assert.Equal("–", page.LastRefresh);
        await page.LoadAsync();
        Assert.Equal((2, 4, 0), (page.CatalogCount, page.CategoryCount, page.ItemCount));
        Assert.Equal(_time.GetLocalNow().ToString("HH:mm", System.Globalization.CultureInfo.InvariantCulture), page.LastRefresh);

        // An MCP server adds items to the same cache in the meantime.
        Cache.Store(CacheBatch.Of(items: [.. Enumerable.Range(1, 3).Select(n => new ItemSummary($"e{n:D31}", $"Item {n}", null, [], [], null))]));
        Assert.Equal(0, page.ItemCount);
        page.ReloadFigures();
        Assert.Equal(3, page.ItemCount);
    }

    [Fact]
    public void Texts() => Assert.Equal("Levels: catalog → category → item. The deepest level that is set applies.", CatalogPageViewModel.LevelsLine);

    public void Dispose() => Directory.Delete(_dir, true);
}
