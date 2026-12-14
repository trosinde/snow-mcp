namespace SnowMcp.Core.Permissions;

/// <summary>A rule value; the order is the strictness (Blocked is strictest).</summary>
public enum Access
{
    Allowed = 0,
    Ask = 1,
    Blocked = 2,
}

/// <summary>Own rule of one catalog, category or item; null = not set (inherit).</summary>
public sealed record LevelRule(Access? Read, Access? Order)
{
    public static LevelRule None { get; } = new(null, null);

    public bool IsEmpty => Read is null && Order is null;
}

public enum Level
{
    Catalog,
    Category,
    Item,
}

/// <summary>All rules of permissions.json (spec catalog-permissions). Values are normalised to what a level allows.</summary>
public sealed class PermissionSettings
{
    public Dictionary<string, LevelRule> Catalogs { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, LevelRule> Categories { get; } = new(StringComparer.Ordinal);

    public Dictionary<string, LevelRule> Items { get; } = new(StringComparer.Ordinal);

    public Access PeopleLookup { get; set; } = Access.Allowed;

    public Access Approvals { get; set; } = Access.Allowed;

    public bool AnyCategoryReadBlocked => Categories.Values.Any(r => r.Read == Access.Blocked);

    public Dictionary<string, LevelRule> Of(Level level) => level switch
    {
        Level.Catalog => Catalogs,
        Level.Category => Categories,
        _ => Items,
    };

    public LevelRule Get(Level level, string sysId) => Of(level).TryGetValue(sysId, out var r) ? r : LevelRule.None;

    /// <summary>Sets a rule after normalising it; an empty rule removes the entry.</summary>
    public void Set(Level level, string sysId, LevelRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        var normal = Normalise(level, rule);
        if (normal.IsEmpty)
        {
            Of(level).Remove(sysId);
        }
        else
        {
            Of(level)[sysId] = normal;
        }
    }

    /// <summary>Read is Allowed or Blocked; Order not on a catalog, at most Ask on a category.</summary>
    public static LevelRule Normalise(Level level, LevelRule rule)
    {
        ArgumentNullException.ThrowIfNull(rule);
        var read = rule.Read is Access.Ask ? null : rule.Read;
        var order = level switch
        {
            Level.Catalog => null,
            Level.Category when rule.Order is Access.Allowed => Access.Ask,
            _ => rule.Order,
        };
        return new LevelRule(read, order);
    }

    public static IReadOnlyList<Access> ReadChoices { get; } = [Access.Allowed, Access.Blocked];

    public static IReadOnlyList<Access> OrderChoices(Level level) => level switch
    {
        Level.Catalog => [],
        Level.Category => [Access.Blocked, Access.Ask],
        _ => [Access.Blocked, Access.Ask, Access.Allowed],
    };

    public PermissionSettings Clone()
    {
        var copy = new PermissionSettings { PeopleLookup = PeopleLookup, Approvals = Approvals };
        foreach (var (k, v) in Catalogs)
        {
            copy.Catalogs[k] = v;
        }

        foreach (var (k, v) in Categories)
        {
            copy.Categories[k] = v;
        }

        foreach (var (k, v) in Items)
        {
            copy.Items[k] = v;
        }

        return copy;
    }
}
