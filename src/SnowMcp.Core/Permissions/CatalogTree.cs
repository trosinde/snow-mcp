using System.Text.Json.Nodes;
using SnowMcp.Core.Catalog;

namespace SnowMcp.Core.Permissions;

/// <summary>A category whose record was seen (top list, detail or as a subcategory with its parent).</summary>
public sealed record CategoryNode(string SysId, string? Title, string? ParentId, string? CatalogId);

/// <summary>
/// Where catalogs, categories and items sit (design D4): built from the cache file plus what a call loaded. A category
/// is placed when its parent chain ends in a top-level category without a cycle.
/// </summary>
public sealed class CatalogTree
{
    private readonly Dictionary<string, CategoryNode> _categories = new(StringComparer.Ordinal);
    private readonly Dictionary<string, string?> _catalogs = new(StringComparer.Ordinal);
    private readonly Dictionary<string, HashSet<string>> _itemCategories = new(StringComparer.Ordinal);
    private readonly Dictionary<string, HashSet<string>> _itemCatalogs = new(StringComparer.Ordinal);

    public static CatalogTree FromCache(JsonObject? cache)
    {
        var tree = new CatalogTree();
        if (cache is null)
        {
            return tree;
        }

        if (cache["catalogs"] is JsonObject catalogs)
        {
            foreach (var (id, c) in catalogs)
            {
                tree._catalogs[id] = Text(c?["title"]);
            }
        }

        if (cache["categories"] is JsonObject categories)
        {
            foreach (var (id, c) in categories)
            {
                tree._categories[id] = new CategoryNode(id, Text(c?["title"]), Text(c?["parent"]), Text(c?["catalog"]));
            }
        }

        if (cache["items"] is JsonObject items)
        {
            foreach (var (id, i) in items)
            {
                tree.Item(id, Ids(i?["categories"]), Ids(i?["catalogs"]));
            }
        }

        return tree;
    }

    public void Add(CatalogInfo catalog)
    {
        ArgumentNullException.ThrowIfNull(catalog);
        _catalogs[catalog.SysId] = catalog.Title ?? (_catalogs.TryGetValue(catalog.SysId, out var t) ? t : null);
    }

    public void Add(CategoryInfo category)
    {
        ArgumentNullException.ThrowIfNull(category);
        var old = _categories.GetValueOrDefault(category.SysId);
        _categories[category.SysId] = new CategoryNode(category.SysId, category.Title ?? old?.Title, category.ParentId ?? old?.ParentId,
            category.CatalogId ?? old?.CatalogId);
        foreach (var sub in category.Subcategories)
        {
            var known = _categories.GetValueOrDefault(sub.SysId);
            _categories[sub.SysId] = new CategoryNode(sub.SysId, sub.Title ?? known?.Title, category.SysId, category.CatalogId ?? known?.CatalogId);
        }
    }

    public void Add(ItemSummary item)
    {
        ArgumentNullException.ThrowIfNull(item);
        Item(item.SysId, item.Categories.Select(r => r.SysId), item.Catalogs.Select(r => r.SysId));
        foreach (var c in item.Categories.Where(c => c.Title is not null && _categories.TryGetValue(c.SysId, out var n) && n.Title is null))
        {
            _categories[c.SysId] = _categories[c.SysId] with { Title = c.Title };
        }
    }

    public CategoryNode? Category(string sysId) => _categories.GetValueOrDefault(sysId);

    public string? CatalogTitle(string sysId) => _catalogs.GetValueOrDefault(sysId);

    public IReadOnlyCollection<string> CategoriesOf(string itemId) =>
        _itemCategories.TryGetValue(itemId, out var s) ? s : [];

    public IReadOnlyCollection<string> CatalogsOf(string itemId) =>
        _itemCatalogs.TryGetValue(itemId, out var s) ? s : [];

    /// <summary>Category chain from <paramref name="categoryId"/> up to its top-level category; null when not placed.</summary>
    public IReadOnlyList<CategoryNode>? Chain(string categoryId)
    {
        var chain = new List<CategoryNode>();
        var seen = new HashSet<string>(StringComparer.Ordinal);
        var id = categoryId;
        while (id is not null)
        {
            if (!seen.Add(id) || !_categories.TryGetValue(id, out var node))
            {
                return null; // cycle or unknown record
            }

            chain.Add(node);
            id = node.ParentId;
        }

        return chain;
    }

    private void Item(string id, IEnumerable<string> categories, IEnumerable<string> catalogs)
    {
        if (!_itemCategories.TryGetValue(id, out var cats))
        {
            _itemCategories[id] = cats = new HashSet<string>(StringComparer.Ordinal);
        }

        cats.UnionWith(categories);
        if (!_itemCatalogs.TryGetValue(id, out var cls))
        {
            _itemCatalogs[id] = cls = new HashSet<string>(StringComparer.Ordinal);
        }

        cls.UnionWith(catalogs);
    }

    private static string? Text(JsonNode? node) => node is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    private static IEnumerable<string> Ids(JsonNode? node) =>
        node is JsonArray a ? a.Select(Text).OfType<string>() : [];
}
