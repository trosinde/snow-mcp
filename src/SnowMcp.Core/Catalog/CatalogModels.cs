namespace SnowMcp.Core.Catalog;

public sealed record Ref(string SysId, string? Title);

public sealed record CatalogInfo(string SysId, string? Title, string? Description);

public sealed record CategoryInfo(string SysId, string? Title, string? Description, string? ParentId, string? CatalogId, IReadOnlyList<Ref> Subcategories)
{
    /// <summary>Number of items as ServiceNow reports it (<c>count</c>), when it does.</summary>
    public int? ItemCount { get; init; }
}

public sealed record ItemSummary(string SysId, string? Name, string? ShortDescription, IReadOnlyList<Ref> Catalogs, IReadOnlyList<Ref> Categories, string? Price);

public sealed record ItemDetail(
    string SysId,
    string? Name,
    string? ShortDescription,
    string? DescriptionHtml,
    string? Price,
    IReadOnlyList<Ref> Catalogs,
    IReadOnlyList<Ref> Categories,
    IReadOnlyList<CatalogVariable> Variables);

/// <summary>One form variable (design D6). <see cref="Fields"/> holds the inputs of a container when ServiceNow returns them.</summary>
public sealed record CatalogVariable(
    string? Name,
    string? Label,
    string Type,
    string? TypeCode,
    bool Mandatory,
    bool Input,
    string? HelpText,
    IReadOnlyList<VariableChoice> Choices,
    string? ReferenceTable,
    bool FieldsNotReadable,
    IReadOnlyList<CatalogVariable> Fields);

public sealed record VariableChoice(string? Value, string? Label);

/// <summary>One page of items; <see cref="More"/> is true when ServiceNow returned a full page.</summary>
public sealed record ItemPage(IReadOnlyList<ItemSummary> Items, int Offset, int Limit)
{
    public bool More => Items.Count >= Limit;

    public int? NextOffset => More ? Offset + Items.Count : null;
}
