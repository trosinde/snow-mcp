using System.Globalization;
using System.Text;
using System.Text.Json;
using SnowMcp.Core.Session;

namespace SnowMcp.Core.Catalog;

/// <summary>
/// Read calls of the ServiceNow Service Catalog API (design D3). Every tool value is URL-encoded; <c>sys_id</c>s are
/// validated before they reach a path. Failures come as <see cref="SessionException"/> with a text for the user.
/// </summary>
public sealed class CatalogClient(ISnowApi api)
{
    public const string Base = "/api/sn_sc/servicecatalog";
    public const int CategoryLimit = 100;

    public async Task<IReadOnlyList<CatalogInfo>> CatalogsAsync(CancellationToken ct)
    {
        using var doc = await GetAsync($"{Base}/catalogs", "the catalogs", ct).ConfigureAwait(false);
        return Results(doc).Select(c => JsonRead.Str(c, "sys_id") is { } id
                ? new CatalogInfo(id, JsonRead.Str(c, "title") ?? JsonRead.Str(c, "name"), JsonRead.Str(c, "description"))
                : null)
            .OfType<CatalogInfo>()
            .ToList();
    }

    public async Task<IReadOnlyList<CategoryInfo>> TopCategoriesAsync(string catalogId, CancellationToken ct)
    {
        SysIds.Check(catalogId);
        var path = $"{Base}/catalogs/{catalogId}/categories?sysparm_top_level_only=true&sysparm_limit={CategoryLimit}";
        using var doc = await GetAsync(path, $"catalog {catalogId}", ct).ConfigureAwait(false);
        return Results(doc).Select(c => ToCategory(c, catalogId)).OfType<CategoryInfo>().ToList();
    }

    public async Task<CategoryInfo> CategoryAsync(string categoryId, CancellationToken ct)
    {
        SysIds.Check(categoryId);
        using var doc = await GetAsync($"{Base}/categories/{categoryId}", $"category {categoryId}", ct).ConfigureAwait(false);
        var result = Result(doc);
        return ToCategory(result, null) ?? new CategoryInfo(categoryId, null, null, null, null, []);
    }

    public async Task<ItemPage> ItemsAsync(string? text, string? catalogId, string? categoryId, int limit, int offset, CancellationToken ct)
    {
        var query = new StringBuilder();
        if (text is not null)
        {
            Append(query, "sysparm_text", text);
        }

        if (catalogId is not null)
        {
            SysIds.Check(catalogId);
            Append(query, "sysparm_catalog", catalogId);
        }

        if (categoryId is not null)
        {
            SysIds.Check(categoryId);
            Append(query, "sysparm_category", categoryId);
        }

        Append(query, "sysparm_limit", limit.ToString(CultureInfo.InvariantCulture));
        Append(query, "sysparm_offset", offset.ToString(CultureInfo.InvariantCulture));
        using var doc = await GetAsync($"{Base}/items?{query}", "the item search", ct).ConfigureAwait(false);
        var items = Results(doc).Select(ToItem).OfType<ItemSummary>().ToList();
        return new ItemPage(items, offset, limit);
    }

    public async Task<ItemDetail> ItemAsync(string itemId, CancellationToken ct)
    {
        SysIds.Check(itemId);
        using var doc = await GetAsync($"{Base}/items/{itemId}", null, ct, notFound: CatalogErrors.ItemNotFound(itemId)).ConfigureAwait(false);
        var r = Result(doc);
        return new ItemDetail(
            JsonRead.Str(r, "sys_id") ?? itemId,
            JsonRead.Str(r, "name"),
            JsonRead.Str(r, "short_description"),
            JsonRead.Str(r, "description"),
            JsonRead.Price(r),
            JsonRead.Refs(r, "catalogs", "sc_catalogs"),
            JsonRead.Refs(r, "categories", "category"),
            VariableMapper.Map(r));
    }

    private static void Append(StringBuilder query, string name, string value)
    {
        if (query.Length > 0)
        {
            query.Append('&');
        }

        query.Append(name).Append('=').Append(Uri.EscapeDataString(value));
    }

    private static CategoryInfo? ToCategory(JsonElement c, string? catalogId)
    {
        if (JsonRead.Str(c, "sys_id") is not { } id)
        {
            return null;
        }

        var parent = c.ValueKind == JsonValueKind.Object && c.TryGetProperty("parent", out var p) ? JsonRead.ToRef(p)?.SysId : null;
        var catalog = c.ValueKind == JsonValueKind.Object && c.TryGetProperty("sc_catalog", out var sc) ? JsonRead.ToRef(sc)?.SysId : null;
        return new CategoryInfo(id, JsonRead.Str(c, "title"), JsonRead.Str(c, "description"), parent, catalog ?? catalogId,
            JsonRead.Refs(c, "subcategories"))
        {
            ItemCount = JsonRead.Int(JsonRead.Str(c, "count")),
        };
    }

    private static ItemSummary? ToItem(JsonElement i) =>
        JsonRead.Str(i, "sys_id") is { } id
            ? new ItemSummary(id, JsonRead.Str(i, "name"), JsonRead.Str(i, "short_description"),
                JsonRead.Refs(i, "catalogs", "sc_catalogs"), JsonRead.Refs(i, "category", "categories"), JsonRead.Price(i))
            : null;

    internal static JsonElement Result(JsonDocument doc) =>
        doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("result", out var r) ? r : default;

    internal static List<JsonElement> Results(JsonDocument doc)
    {
        var r = Result(doc);
        return r.ValueKind == JsonValueKind.Array ? [.. r.EnumerateArray()] : [];
    }

    private Task<JsonDocument> GetAsync(string path, string? what, CancellationToken ct, string? notFound = null) =>
        GetJsonAsync(api, path, what, ct, notFound);

    /// <summary>GET with the status and JSON checks every client uses.</summary>
    internal static async Task<JsonDocument> GetJsonAsync(ISnowApi api, string path, string? what, CancellationToken ct, string? notFound = null)
    {
        var response = await api.GetAsync(path, ct).ConfigureAwait(false);
        if (response.Status == 404 && notFound is not null)
        {
            throw new SessionException(notFound);
        }

        if (response.Status is < 200 or > 299)
        {
            throw new SessionException(CatalogErrors.Status(response.Status, what ?? "the item", ErrorMessage(response.Body)));
        }

        try
        {
            return JsonDocument.Parse(response.Body);
        }
        catch (JsonException ex)
        {
            throw new SessionException(CatalogErrors.NotJson(what ?? "the item"), ex);
        }
    }

    /// <summary><c>error.message</c> of a ServiceNow error body, at most 300 characters.</summary>
    internal static string? ErrorMessage(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.ValueKind == JsonValueKind.Object && doc.RootElement.TryGetProperty("error", out var e)
                && JsonRead.Str(e, "message") is { } message)
            {
                return message.Length > 300 ? message[..300] : message;
            }
        }
        catch (JsonException)
        {
        }

        return null;
    }
}

/// <summary>Texts of catalog failures, quoted in the spec catalog-read.</summary>
public static class CatalogErrors
{
    public static string ItemNotFound(string sysId) => $"Catalog item {sysId} not found or not visible to you.";

    public static string Status(int status, string what, string? message) =>
        message is null
            ? $"ServiceNow answered {status} for {what}."
            : $"ServiceNow answered {status} for {what}: {message}";

    public static string NotJson(string what) => $"ServiceNow did not answer with JSON for {what}.";
}

/// <summary>ServiceNow <c>sys_id</c>: exactly 32 hexadecimal characters.</summary>
public static class SysIds
{
    public const string BadSysId = "sys_id must be 32 hexadecimal characters.";

    public static bool IsValid(string? value) => value is { Length: 32 } && value.All(char.IsAsciiHexDigit);

    public static void Check(string value)
    {
        if (!IsValid(value))
        {
            throw new ArgumentException(BadSysId, nameof(value));
        }
    }
}
