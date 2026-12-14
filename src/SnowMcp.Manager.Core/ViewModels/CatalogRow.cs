using SnowMcp.Core.Permissions;
using SnowMcp.Manager.Core.Mvvm;

namespace SnowMcp.Manager.Core.ViewModels;

public enum RowKind
{
    AllCatalogs,
    Catalog,
    Category,
    Item,
    LoadMore,
}

/// <summary>One line of the table "Catalog / category / item" (spec catalog-permissions-page).</summary>
public sealed class CatalogRow : ObservableObject
{
    public const string Inherit = "Inherit";

    private readonly CatalogPageViewModel _page;
    private string _info = "";
    private bool _isExpanded;
    private string _readChoice = Inherit;
    private string _orderChoice = Inherit;
    private Effective _effective = new(Access.Allowed, Reasons.Default, Access.Blocked, Reasons.Default);

    internal CatalogRow(CatalogPageViewModel page, RowKind kind, string sysId, string title, CatalogRow? parent)
    {
        _page = page;
        Kind = kind;
        SysId = sysId;
        Title = title;
        Parent = parent;
        Depth = parent is null ? 0 : parent.Depth + 1;
    }

    public RowKind Kind { get; }

    public string SysId { get; }

    public string Title { get; }

    public CatalogRow? Parent { get; }

    public int Depth { get; }

    public string? Url { get; init; }

    public string? CatalogId { get; init; }

    /// <summary>Items of a category as ServiceNow reports them (<c>count</c>).</summary>
    public int? ItemCount { get; init; }

    internal int LoadedItems { get; set; }

    internal bool Loaded { get; set; }

    public bool IsCategory => Kind == RowKind.Category;

    public bool IsLoadMore => Kind == RowKind.LoadMore;

    public bool HasUrl => Url is not null;

    public bool CanExpand => Kind is RowKind.Catalog or RowKind.Category;

    public bool IsEditable => Kind is RowKind.Catalog or RowKind.Category or RowKind.Item;

    public bool HasOrder => Kind is RowKind.Category or RowKind.Item;

    public Level Level => Kind switch
    {
        RowKind.Catalog => Level.Catalog,
        RowKind.Category => Level.Category,
        _ => Level.Item,
    };

    public string Info
    {
        get => _info;
        set => Set(ref _info, value);
    }

    public bool IsExpanded
    {
        get => _isExpanded;
        set => Set(ref _isExpanded, value);
    }

    public IReadOnlyList<string> ReadChoices => IsEditable ? [Inherit, .. PermissionSettings.ReadChoices.Select(a => a.ToString())] : [];

    public IReadOnlyList<string> OrderChoices => HasOrder ? [Inherit, .. PermissionSettings.OrderChoices(Level).Select(a => a.ToString())] : [];

    public string ReadChoice
    {
        get => _readChoice;
        set
        {
            if (Set(ref _readChoice, value))
            {
                _page.OnRuleChanged(this);
            }
        }
    }

    public string OrderChoice
    {
        get => _orderChoice;
        set
        {
            if (Set(ref _orderChoice, value))
            {
                _page.OnRuleChanged(this);
            }
        }
    }

    public bool HasOverride => _readChoice != Inherit || _orderChoice != Inherit;

    public string OverrideText => HasOverride && Kind == RowKind.Item ? "override" : "";

    public Effective Effective => _effective;

    public string ReadValue => _effective.Read.ToString();

    public bool ReadInherited => _readChoice == Inherit;

    public string OrderValue => _effective.Order.ToString();

    public bool OrderInherited => _orderChoice == Inherit;

    /// <summary>"read only", "order with approval", "order directly" or "hidden from the assistant".</summary>
    public string EffectiveText => Kind == RowKind.LoadMore ? "" : EffectiveTexts.Of(_effective, HasOrder || Kind == RowKind.AllCatalogs);

    /// <summary>Sets the choices from the rules without marking a change.</summary>
    internal void Show(LevelRule rule, Effective effective)
    {
        _readChoice = rule.Read?.ToString() ?? Inherit;
        _orderChoice = rule.Order?.ToString() ?? Inherit;
        _effective = effective;
        OnPropertyChanged(string.Empty);
    }

    internal LevelRule Rule => new(Parse(_readChoice), Parse(_orderChoice));

    private static Access? Parse(string choice) => Enum.TryParse<Access>(choice, out var a) ? a : null;
}

public static class EffectiveTexts
{
    public const string ReadOnly = "read only";
    public const string WithApproval = "order with approval";
    public const string Directly = "order directly";
    public const string Hidden = "hidden from the assistant";

    public static string Of(Effective e, bool withOrder)
    {
        ArgumentNullException.ThrowIfNull(e);
        if (e.Read == Access.Blocked)
        {
            return Hidden;
        }

        return !withOrder ? ReadOnly : e.Order switch
        {
            Access.Ask => WithApproval,
            Access.Allowed => Directly,
            _ => ReadOnly,
        };
    }
}
