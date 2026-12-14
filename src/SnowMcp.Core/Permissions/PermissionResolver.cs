namespace SnowMcp.Core.Permissions;

/// <summary>Effective rule with the reason of each part (spec "Reason of a result").</summary>
public sealed record Effective(Access Read, string ReadReason, Access Order, string OrderReason)
{
    /// <summary>Text of the approval window's row "Rule", e.g. "Ask, inherited from the category Software".</summary>
    public string OrderRuleText => $"{Order}, {char.ToLowerInvariant(OrderReason[0])}{OrderReason[1..]}";
}

public static class Reasons
{
    public const string Default = "Default";
    public const string OnItem = "Set on the item";
    public const string OnCategory = "Set on the category";
    public const string OnCatalog = "Set on the catalog";
    public const string UnknownPlace = "Place in the catalog unknown";

    public static string FromCategory(string? title) => $"Inherited from the category {title ?? "(unnamed)"}";

    public static string FromCatalog(string? title) => $"Inherited from the catalog {title ?? "(unnamed)"}";
}

/// <summary>
/// Resolves Read and Order (design D3): deepest level set wins per path, strictest path wins, Read Blocked blocks
/// Order, a category's Order is at most Ask.
/// </summary>
public sealed class PermissionResolver(PermissionSettings settings, CatalogTree tree)
{
    private const Access DefaultRead = Access.Allowed;
    private const Access DefaultOrder = Access.Blocked;

    public PermissionSettings Settings => settings;

    public CatalogTree Tree => tree;

    public Effective Catalog(string catalogId)
    {
        var rule = settings.Get(Level.Catalog, catalogId);
        var read = rule.Read is { } r ? (r, Reasons.OnCatalog) : (DefaultRead, Reasons.Default);
        return Finish(read, (DefaultOrder, Reasons.Default));
    }

    /// <summary>A category: its own rule, then parents, then its catalog. Not placed: like an unplaced item.</summary>
    public Effective Category(string categoryId, string? catalogHint = null)
    {
        var chain = tree.Chain(categoryId);
        if (chain is null)
        {
            var own = settings.Get(Level.Category, categoryId);
            return Unplaced(own, catalogHint is null ? [] : [catalogHint], Reasons.OnCategory);
        }

        var (read, order) = Walk(chain, null, CatalogOf(chain, catalogHint));
        return Finish(read, order);
    }

    /// <summary>An item: each of its categories is one path; the strictest path wins.</summary>
    public Effective Item(string itemId)
    {
        var own = settings.Get(Level.Item, itemId);
        var categories = tree.CategoriesOf(itemId);
        var catalogs = tree.CatalogsOf(itemId);
        if (categories.Count == 0)
        {
            var catalogRead = Strictest(catalogs.Select(CatalogRead).ToList(), (DefaultRead, Reasons.Default));
            var read = own.Read is { } r ? (r, Reasons.OnItem) : catalogRead;
            var order = own.Order is { } o ? (o, Reasons.OnItem) : (DefaultOrder, Reasons.Default);
            return Finish(read, order);
        }

        var paths = new List<((Access, string) Read, (Access, string) Order)>();
        foreach (var categoryId in categories)
        {
            var chain = tree.Chain(categoryId);
            if (chain is null)
            {
                return Unplaced(own, catalogs, Reasons.OnItem);
            }

            paths.Add(Walk(chain, own, CatalogOf(chain, catalogs.FirstOrDefault())));
        }

        return Finish(Strictest(paths.Select(p => p.Read).ToList(), (DefaultRead, Reasons.Default)),
            Strictest(paths.Select(p => p.Order).ToList(), (DefaultOrder, Reasons.Default)));
    }

    private static string[] CatalogOf(IReadOnlyList<CategoryNode> chain, string? hint) =>
        chain[^1].CatalogId is { } id ? [id] : hint is null ? [] : [hint];

    /// <summary>
    /// One path: the item's own rule (when <paramref name="item"/> is set), then each category of the chain, then the
    /// catalog. For a category itself (<paramref name="item"/> null) its own rule reads "Set on the category".
    /// </summary>
    private ((Access, string) Read, (Access, string) Order) Walk(IReadOnlyList<CategoryNode> chain, LevelRule? item, string[] catalogs)
    {
        (Access, string)? read = item?.Read is { } ir ? (ir, Reasons.OnItem) : null;
        (Access, string)? order = item?.Order is { } io ? (io, Reasons.OnItem) : null;
        for (var i = 0; i < chain.Count; i++)
        {
            var rule = settings.Get(Level.Category, chain[i].SysId);
            var reason = item is null && i == 0 ? Reasons.OnCategory : Reasons.FromCategory(chain[i].Title);
            read ??= rule.Read is { } r ? (r, reason) : null;
            order ??= rule.Order is { } o ? (o == Access.Allowed ? Access.Ask : o, reason) : null;
        }

        read ??= Strictest(catalogs.Select(CatalogRead).ToList(), (DefaultRead, Reasons.Default));
        order ??= (DefaultOrder, Reasons.Default);
        return (read.Value, order.Value);
    }

    private (Access, string)? CatalogRead(string catalogId) =>
        settings.Get(Level.Catalog, catalogId).Read is { } r ? (r, Reasons.FromCatalog(tree.CatalogTitle(catalogId))) : null;

    /// <summary>Place unknown: fail closed when any category Read rule could hide it (spec).</summary>
    private Effective Unplaced(LevelRule own, IEnumerable<string> catalogs, string ownReason)
    {
        // An own Read rule is the deepest level, so the place does not matter for Read.
        if (own.Read is null && settings.AnyCategoryReadBlocked)
        {
            return new Effective(Access.Blocked, Reasons.UnknownPlace, Access.Blocked, Reasons.UnknownPlace);
        }

        var catalogRead = Strictest(catalogs.Select(CatalogRead).ToList(), (DefaultRead, Reasons.Default));
        var read = own.Read is { } r ? (r, ownReason) : catalogRead;
        // Category Order rules cannot be applied, so only an own rule may open ordering, and never beyond Ask.
        var order = own.Order is { } o ? (o == Access.Allowed ? Access.Ask : o, ownReason) : (DefaultOrder, Reasons.UnknownPlace);
        return Finish(read, order);
    }

    private static (Access, string) Strictest(List<(Access, string)?> values, (Access, string) fallback)
    {
        var set = values.OfType<(Access, string)>().ToList();
        return set.Count == 0 ? fallback : set.OrderByDescending(v => v.Item1).First();
    }

    private static (Access, string) Strictest(List<(Access, string)> values, (Access, string) fallback) =>
        values.Count == 0 ? fallback : values.OrderByDescending(v => v.Item1).First();

    private static Effective Finish((Access Value, string Reason) read, (Access Value, string Reason) order) =>
        read.Value == Access.Blocked
            ? new Effective(Access.Blocked, read.Reason, Access.Blocked, read.Reason)
            : new Effective(read.Value, read.Reason, order.Value, order.Reason);
}
