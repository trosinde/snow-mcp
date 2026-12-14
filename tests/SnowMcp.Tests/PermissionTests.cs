using SnowMcp.Core.Catalog;
using SnowMcp.Core.Permissions;

namespace SnowMcp.Tests;

internal static class Ids
{
    public const string Catalog = "c0000000000000000000000000000001";
    public const string Software = "d0000000000000000000000000000021";
    public const string Licences = "d0000000000000000000000000000022";
    public const string Hardware = "d0000000000000000000000000000001";
    public const string Loan = "d0000000000000000000000000000031";
    public const string Hr = "d0000000000000000000000000000041";
    public const string Unknown = "d0000000000000000000000000000099";
    public const string Visio = "e0000000000000000000000000000011";
    public const string Laptop = "e0000000000000000000000000000012";
    public const string Licence = "e0000000000000000000000000000013";
    public const string Stray = "e0000000000000000000000000000014";

    /// <summary>Service Catalog: Software › Licences, Hardware, Loan devices, HR cases.</summary>
    public static CatalogTree Tree()
    {
        var tree = new CatalogTree();
        tree.Add(new CatalogInfo(Catalog, "Service Catalog", null));
        tree.Add(new CategoryInfo(Software, "Software", null, null, Catalog, [new Ref(Licences, "Licences")]));
        tree.Add(new CategoryInfo(Hardware, "Hardware", null, null, Catalog, []));
        tree.Add(new CategoryInfo(Loan, "Loan devices", null, null, Catalog, []));
        tree.Add(new CategoryInfo(Hr, "HR cases", null, null, Catalog, []));
        tree.Add(Item(Visio, Software));
        tree.Add(Item(Laptop, Hardware, Loan));
        tree.Add(Item(Licence, Licences));
        tree.Add(Item(Stray, Unknown));
        return tree;
    }

    public static ItemSummary Item(string id, params string[] categories) =>
        new(id, "Item", null, [new Ref(Catalog, "Service Catalog")], categories.Select(c => new Ref(c, null)).ToList(), null);
}

public sealed class PermissionStoreTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("snowmcp-perm-").FullName;

    private string File => Path.Combine(_dir, "permissions.json");

    [Fact]
    public void Missing_file_gives_defaults()
    {
        var load = new PermissionStore(File).Load();
        Assert.False(load.Damaged);
        Assert.Empty(load.Settings.Items);
        Assert.Equal(Access.Allowed, load.Settings.PeopleLookup);
        Assert.Equal(Access.Allowed, load.Settings.Approvals);
    }

    [Fact]
    public void Unknown_values_are_dropped_and_category_order_allowed_reads_as_ask()
    {
        System.IO.File.WriteAllText(File, $$"""
            { "items": { "{{Ids.Visio}}": { "read": "Maybe", "order": "Allowed" }, "not-an-id": { "read": "Blocked" } },
              "categories": { "{{Ids.Software}}": { "order": "Allowed", "read": "Ask" } },
              "catalogs": { "{{Ids.Catalog}}": { "order": "Allowed", "read": "Blocked" } },
              "peopleLookup": "Blocked", "approvals": "1" }
            """);
        var s = new PermissionStore(File).Load().Settings;
        Assert.Equal(new LevelRule(null, Access.Allowed), s.Items[Ids.Visio]);
        Assert.Single(s.Items);
        Assert.Equal(new LevelRule(null, Access.Ask), s.Categories[Ids.Software]);
        Assert.Equal(new LevelRule(Access.Blocked, null), s.Catalogs[Ids.Catalog]);
        Assert.Equal(Access.Blocked, s.PeopleLookup);
        Assert.Equal(Access.Allowed, s.Approvals);
    }

    [Fact]
    public void Broken_json_is_damaged()
    {
        System.IO.File.WriteAllText(File, """{ "items": """);
        Assert.True(new PermissionStore(File).Load().Damaged);
    }

    [Fact]
    public void Round_trip_and_reload_after_change()
    {
        var store = new PermissionStore(File);
        var s = new PermissionSettings { Approvals = Access.Blocked };
        s.Set(Level.Item, Ids.Visio, new LevelRule(Access.Blocked, null));
        store.Save(s);
        Assert.Equal(Access.Blocked, store.Load().Settings.Items[Ids.Visio].Read);
        Assert.Equal(Access.Blocked, store.Load().Settings.Approvals);

        s.Set(Level.Item, Ids.Visio, LevelRule.None);
        new PermissionStore(File).Save(s);
        System.IO.File.SetLastWriteTimeUtc(File, DateTime.UtcNow.AddSeconds(5));
        Assert.Empty(store.Load().Settings.Items);
        Assert.Empty(Directory.GetFiles(_dir, "*.tmp"));
    }

    [Fact]
    public void Store_sits_next_to_the_settings_file()
    {
        var paths = new SnowMcp.Core.AppPaths(_dir, Path.Combine(_dir, "cfg", "settings.json"), "");
        Assert.Equal(Path.Combine(_dir, "cfg", "permissions.json"), PermissionStore.For(paths).File);
    }

    [Fact]
    public void Choices_per_level()
    {
        Assert.Empty(PermissionSettings.OrderChoices(Level.Catalog));
        Assert.Equal([Access.Blocked, Access.Ask], PermissionSettings.OrderChoices(Level.Category));
        Assert.Equal([Access.Blocked, Access.Ask, Access.Allowed], PermissionSettings.OrderChoices(Level.Item));
    }

    public void Dispose() => Directory.Delete(_dir, true);
}

public class PermissionResolverTests
{
    private readonly PermissionSettings _s = new();

    private Effective Item(string id) => new PermissionResolver(_s, Ids.Tree()).Item(id);

    [Fact]
    public void Defaults()
    {
        var e = Item(Ids.Visio);
        Assert.Equal(new Effective(Access.Allowed, "Default", Access.Blocked, "Default"), e);
    }

    [Fact]
    public void Subcategory_inherits_from_parent()
    {
        _s.Set(Level.Category, Ids.Software, new LevelRule(null, Access.Ask));
        var e = Item(Ids.Licence);
        Assert.Equal(Access.Ask, e.Order);
        Assert.Equal("Inherited from the category Software", e.OrderReason);
        Assert.Equal("Ask, inherited from the category Software", e.OrderRuleText);
    }

    [Fact]
    public void Item_overrides_category()
    {
        _s.Set(Level.Category, Ids.Software, new LevelRule(null, Access.Ask));
        _s.Set(Level.Item, Ids.Visio, new LevelRule(null, Access.Allowed));
        var e = Item(Ids.Visio);
        Assert.Equal((Access.Allowed, "Set on the item"), (e.Order, e.OrderReason));
    }

    [Fact]
    public void Category_order_allowed_counts_as_ask()
    {
        _s.Categories[Ids.Software] = new LevelRule(null, Access.Allowed); // bypasses Set, as a hand-edited file could
        Assert.Equal(Access.Ask, Item(Ids.Visio).Order);
    }

    [Fact]
    public void Strictest_path_wins()
    {
        _s.Set(Level.Category, Ids.Hardware, new LevelRule(null, Access.Ask));
        _s.Set(Level.Category, Ids.Loan, new LevelRule(null, Access.Blocked));
        var e = Item(Ids.Laptop);
        Assert.Equal((Access.Blocked, "Inherited from the category Loan devices"), (e.Order, e.OrderReason));
    }

    [Fact]
    public void Read_blocked_on_catalog_blocks_order()
    {
        _s.Set(Level.Catalog, Ids.Catalog, new LevelRule(Access.Blocked, null));
        _s.Set(Level.Item, Ids.Visio, new LevelRule(null, Access.Allowed));
        var e = Item(Ids.Visio);
        Assert.Equal(new Effective(Access.Blocked, "Inherited from the catalog Service Catalog", Access.Blocked, "Inherited from the catalog Service Catalog"), e);
    }

    [Fact]
    public void Category_own_rule_reason()
    {
        _s.Set(Level.Category, Ids.Hr, new LevelRule(Access.Blocked, null));
        var e = new PermissionResolver(_s, Ids.Tree()).Category(Ids.Hr);
        Assert.Equal((Access.Blocked, "Set on the category"), (e.Read, e.ReadReason));
    }

    [Fact]
    public void Unknown_place_fails_closed_only_with_category_read_rules()
    {
        Assert.Equal(Access.Allowed, Item(Ids.Stray).Read);
        _s.Set(Level.Category, Ids.Hr, new LevelRule(Access.Blocked, null));
        var e = Item(Ids.Stray);
        Assert.Equal((Access.Blocked, "Place in the catalog unknown"), (e.Read, e.ReadReason));
        _s.Set(Level.Item, Ids.Stray, new LevelRule(Access.Allowed, Access.Allowed));
        e = Item(Ids.Stray);
        Assert.Equal(Access.Allowed, e.Read);
        Assert.Equal(Access.Ask, e.Order);
    }

    [Fact]
    public void Cycle_counts_as_unknown_place()
    {
        var tree = new CatalogTree();
        tree.Add(new CategoryInfo(Ids.Software, "A", null, Ids.Licences, Ids.Catalog, []));
        tree.Add(new CategoryInfo(Ids.Licences, "B", null, Ids.Software, Ids.Catalog, []));
        Assert.Null(tree.Chain(Ids.Software));
    }
}
