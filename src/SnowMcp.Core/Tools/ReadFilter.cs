using SnowMcp.Core.Catalog;
using SnowMcp.Core.Permissions;

namespace SnowMcp.Core.Tools;

/// <summary>
/// Read check of one tool call (spec catalog-permissions, design D4/D5): places entries in the tree from the cache
/// and the call's own results, loads unknown categories once when a category Read rule could hide them, and answers
/// whether the assistant may see a catalog, category or item.
/// </summary>
public sealed class ReadFilter
{
    public const int MaxCategoryLoads = 10;

    private readonly CatalogClient _catalog;
    private readonly ICatalogCacheWriter _cache;
    private int _loads;

    public ReadFilter(PermissionSettings settings, CatalogTree tree, CatalogClient catalog, ICatalogCacheWriter cache)
    {
        Resolver = new PermissionResolver(settings, tree);
        _catalog = catalog;
        _cache = cache;
    }

    public PermissionResolver Resolver { get; }

    private CatalogTree Tree => Resolver.Tree;

    public static string CategoryNotVisible(string sysId) => $"Category {sysId} not found or not visible to you.";

    public static string CatalogNotVisible(string sysId) => $"Catalog {sysId} not found or not visible to you.";

    public void Learn(CacheBatch batch)
    {
        ArgumentNullException.ThrowIfNull(batch);
        foreach (var c in batch.Catalogs)
        {
            Tree.Add(c);
        }

        foreach (var c in batch.Categories)
        {
            Tree.Add(c);
        }

        foreach (var i in batch.Items)
        {
            Tree.Add(i);
        }
    }

    /// <summary>
    /// Loads the records of categories that are not placed, only when a category Read rule exists or
    /// <paramref name="always"/> is set (an order needs the place for its Order rule).
    /// </summary>
    public async Task PlaceAsync(IEnumerable<string> categoryIds, CancellationToken ct, bool always = false)
    {
        if (!always && !Resolver.Settings.AnyCategoryReadBlocked)
        {
            return;
        }

        var queue = new Queue<string>(categoryIds.Distinct(StringComparer.Ordinal));
        while (queue.Count > 0 && _loads < MaxCategoryLoads)
        {
            var id = queue.Dequeue();
            if (!SysIds.IsValid(id) || Tree.Chain(id) is not null)
            {
                continue;
            }

            // Walk up to the first unknown record and load that one.
            var missing = id;
            var seen = new HashSet<string>(StringComparer.Ordinal);
            while (Tree.Category(missing) is { ParentId: { } parent } && seen.Add(missing))
            {
                missing = parent;
            }

            if (Tree.Category(missing) is not null)
            {
                continue; // a cycle: stays unplaced
            }

            _loads++;
            try
            {
                var info = await _catalog.CategoryAsync(missing, ct).ConfigureAwait(false);
                Tree.Add(info);
                _cache.Store(CacheBatch.Of(categories: [info]));
                queue.Enqueue(id);
            }
            catch (Session.SessionException)
            {
                // Not loadable (deleted, no access): the entry stays unplaced and fails closed.
            }
        }
    }

    public Task PlaceItemsAsync(IEnumerable<ItemSummary> items, CancellationToken ct, bool always = false) =>
        PlaceAsync(items.SelectMany(i => Tree.CategoriesOf(i.SysId)), ct, always);

    public bool CanSeeCatalog(string catalogId) => Resolver.Catalog(catalogId).Read != Access.Blocked;

    public bool CanSeeCategory(string categoryId, string? catalogHint = null) =>
        Resolver.Category(categoryId, catalogHint).Read != Access.Blocked;

    public bool CanSeeItem(string itemId) => Resolver.Item(itemId).Read != Access.Blocked;
}
