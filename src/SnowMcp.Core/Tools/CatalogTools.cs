using System.Text.Json.Nodes;
using SnowMcp.Core.Catalog;
using SnowMcp.Core.Session;

namespace SnowMcp.Core.Tools;

/// <summary>The read-only catalog tools of the spec catalog-read.</summary>
public static class CatalogTools
{
    public const int SearchDefaultLimit = 20;
    public const int MaxLimit = 50;
    public const int CategoryPage = 50;

    public static IReadOnlyList<ToolDefinition> All { get; } =
    [
        new(
            "snow_search_items",
            "Search catalog items",
            "Searches the ServiceNow service catalog for items by text (server-side, finds items never loaded). Returns sys_id, name, short description, catalog, category, price and url per hit, page by page.",
            Schema(
                "query",
                ("query", Text("Search text, 2 to 100 characters.")),
                ("catalog", Text("Optional catalog sys_id to search in.")),
                ("category", Text("Optional category sys_id to search in.")),
                ("limit", Number("Hits per page, 1 to 50, default 20.")),
                ("offset", Number("Hits to skip, default 0; use next_offset of the previous answer."))),
            SearchAsync),
        new(
            "snow_list_categories",
            "Browse catalogs and categories",
            "Browses the service catalog step by step. Without arguments: catalogs with their top-level categories. With catalog: its top-level categories. With category: its subcategories and one page of 50 items.",
            Schema(
                null,
                ("catalog", Text("Catalog sys_id.")),
                ("category", Text("Category sys_id.")),
                ("offset", Number("Items to skip in the category, default 0; use next_offset of the previous answer."))),
            ListAsync),
        new(
            "snow_get_item",
            "Read a catalog item",
            "Reads one catalog item: description as plain text, price, catalogs, categories, url and its form variables (type, mandatory, choices, reference table).",
            Schema("sys_id", ("sys_id", Text("Item sys_id (32 hexadecimal characters)."))),
            GetItemAsync),
    ];

    public static ToolDefinition? Find(string name) => All.FirstOrDefault(t => t.Name == name);

    private static async Task<ToolOutput> SearchAsync(ToolInvocation call)
    {
        var a = call.Args;
        var query = a.Query();
        var catalog = a.OptionalSysId("catalog");
        var category = a.OptionalSysId("category");
        var limit = a.Number("limit", SearchDefaultLimit, 1, MaxLimit, ToolArgs.LimitRange);
        var offset = a.Number("offset", 0, 0, int.MaxValue, ToolArgs.OffsetRange);

        var page = await call.Catalog.ItemsAsync(query, catalog, category, limit, offset, call.CancellationToken).ConfigureAwait(false);
        var batch = CacheBatch.Of(items: page.Items);
        call.Cache.Store(batch);
        call.Filter.Learn(batch);
        await call.Filter.PlaceItemsAsync(page.Items, call.CancellationToken).ConfigureAwait(false);
        var visible = page.Items.Where(i => call.Filter.CanSeeItem(i.SysId)).ToList();
        var json = new JsonObject { ["items"] = Items(visible, call.Settings) };
        Paging(json, page);
        return new ToolOutput(json, visible.Count);
    }

    private static async Task<ToolOutput> ListAsync(ToolInvocation call)
    {
        var a = call.Args;
        var catalog = a.OptionalSysId("catalog");
        var category = a.OptionalSysId("category");
        var offset = a.Number("offset", 0, 0, int.MaxValue, ToolArgs.OffsetRange);
        var ct = call.CancellationToken;

        if (category is not null)
        {
            var info = await call.Catalog.CategoryAsync(category, ct).ConfigureAwait(false);
            call.Filter.Learn(CacheBatch.Of(categories: [info]));
            await call.Filter.PlaceAsync([category], ct).ConfigureAwait(false);
            if (!call.Filter.CanSeeCategory(category, catalog))
            {
                throw new SessionException(ReadFilter.CategoryNotVisible(category));
            }

            var page = await call.Catalog.ItemsAsync(null, catalog, category, CategoryPage, offset, ct).ConfigureAwait(false);
            // Every item of the page sits in this category, whatever its own category field says.
            var items = page.Items
                .Select(i => i.Categories.Any(c => c.SysId == category) ? i : i with { Categories = [.. i.Categories, new Ref(category, info.Title)] })
                .ToList();
            var batch = CacheBatch.Of(categories: [info], items: items);
            call.Cache.Store(batch);
            call.Filter.Learn(batch);
            await call.Filter.PlaceItemsAsync(items, ct).ConfigureAwait(false);
            var subs = info.Subcategories.Where(s => call.Filter.CanSeeCategory(s.SysId, catalog)).ToList();
            var visible = items.Where(i => call.Filter.CanSeeItem(i.SysId)).ToList();
            var json = new JsonObject
            {
                ["category"] = Category(info, call.Settings),
                ["subcategories"] = new JsonArray(subs.Select(s => (JsonNode)Ref(s, call.Settings)).ToArray()),
                ["items"] = Items(visible, call.Settings),
            };
            Paging(json, page);
            return new ToolOutput(json, subs.Count + visible.Count);
        }

        if (catalog is not null)
        {
            if (!call.Filter.CanSeeCatalog(catalog))
            {
                throw new SessionException(ReadFilter.CatalogNotVisible(catalog));
            }

            var tops = await call.Catalog.TopCategoriesAsync(catalog, ct).ConfigureAwait(false);
            var batch = CacheBatch.Of(categories: tops);
            call.Cache.Store(batch);
            call.Filter.Learn(batch);
            var visible = tops.Where(c => call.Filter.CanSeeCategory(c.SysId, catalog)).ToList();
            return new ToolOutput(new JsonObject { ["catalog"] = catalog, ["categories"] = Categories(visible, call.Settings) }, visible.Count);
        }

        var all = await call.Catalog.CatalogsAsync(ct).ConfigureAwait(false);
        call.Filter.Learn(CacheBatch.Of(catalogs: all));
        var catalogs = all.Where(c => call.Filter.CanSeeCatalog(c.SysId)).ToList();
        var list = new JsonArray();
        var allTops = new List<CategoryInfo>();
        foreach (var c in catalogs)
        {
            var loaded = await call.Catalog.TopCategoriesAsync(c.SysId, ct).ConfigureAwait(false);
            allTops.AddRange(loaded);
            call.Filter.Learn(CacheBatch.Of(categories: loaded));
            var tops = loaded.Where(t => call.Filter.CanSeeCategory(t.SysId, c.SysId)).ToList();
            list.Add(new JsonObject
            {
                ["sys_id"] = c.SysId,
                ["title"] = c.Title,
                ["description"] = c.Description,
                ["categories"] = Categories(tops, call.Settings),
            });
        }

        call.Cache.Store(CacheBatch.Of(catalogs: all, categories: allTops));
        return new ToolOutput(new JsonObject { ["catalogs"] = list }, catalogs.Count);
    }

    private static async Task<ToolOutput> GetItemAsync(ToolInvocation call)
    {
        var id = call.Args.SysId("sys_id");
        call.LogSysId = id;
        var item = await call.Catalog.ItemAsync(id, call.CancellationToken).ConfigureAwait(false);
        var summary = new ItemSummary(item.SysId, item.Name, item.ShortDescription, item.Catalogs, item.Categories, item.Price);
        var batch = CacheBatch.Of(items: [summary]);
        call.Cache.Store(batch);
        call.Filter.Learn(batch);
        await call.Filter.PlaceItemsAsync([summary], call.CancellationToken).ConfigureAwait(false);
        if (!call.Filter.CanSeeItem(item.SysId))
        {
            // Same text as a missing item: a blocked item must not be told apart.
            throw new SessionException(CatalogErrors.ItemNotFound(id));
        }

        var (text, truncated) = HtmlText.ToPlain(item.DescriptionHtml);
        var json = new JsonObject
        {
            ["sys_id"] = item.SysId,
            ["name"] = item.Name,
            ["short_description"] = item.ShortDescription,
            ["description"] = text,
        };
        if (truncated)
        {
            json["description_truncated"] = true;
        }

        if (item.Price is not null)
        {
            json["price"] = item.Price;
        }

        json["catalogs"] = new JsonArray(item.Catalogs.Select(r => (JsonNode)new JsonObject { ["sys_id"] = r.SysId, ["title"] = r.Title }).ToArray());
        json["categories"] = new JsonArray(item.Categories.Select(r => (JsonNode)Ref(r, call.Settings)).ToArray());
        json["url"] = SnowLinks.Item(call.Settings, item.SysId);
        json["variables"] = Variables(item.Variables);
        return new ToolOutput(json, 1);
    }

    private static JsonArray Variables(IReadOnlyList<CatalogVariable> variables) =>
        new(variables.Select(v =>
        {
            var o = new JsonObject
            {
                ["name"] = v.Name,
                ["label"] = v.Label,
                ["type"] = v.Type,
                ["mandatory"] = v.Mandatory,
            };
            if (v.TypeCode is not null)
            {
                o["type_code"] = v.TypeCode;
            }

            if (!v.Input)
            {
                o["input"] = false;
            }

            if (v.HelpText is not null)
            {
                o["help_text"] = HtmlText.ToPlain(v.HelpText, 1000).Text;
            }

            if (v.Choices.Count > 0)
            {
                o["choices"] = new JsonArray(v.Choices.Select(c => (JsonNode)new JsonObject { ["value"] = c.Value, ["label"] = c.Label }).ToArray());
            }

            if (v.ReferenceTable is not null)
            {
                o["reference_table"] = v.ReferenceTable;
            }

            if (v.FieldsNotReadable)
            {
                o["fields_not_readable"] = true;
            }

            if (v.Fields.Count > 0)
            {
                o["fields"] = Variables(v.Fields);
            }

            return (JsonNode)o;
        }).ToArray());

    private static JsonArray Items(IReadOnlyList<ItemSummary> items, SnowSettings settings) =>
        new(items.Select(i =>
        {
            var o = new JsonObject
            {
                ["sys_id"] = i.SysId,
                ["name"] = i.Name,
                ["short_description"] = i.ShortDescription,
            };
            if (i.Catalogs.Count > 0)
            {
                o["catalog"] = i.Catalogs[0].Title ?? i.Catalogs[0].SysId;
            }

            if (i.Categories.Count > 0)
            {
                o["category"] = i.Categories[0].Title ?? i.Categories[0].SysId;
            }

            if (i.Price is not null)
            {
                o["price"] = i.Price;
            }

            o["url"] = SnowLinks.Item(settings, i.SysId);
            return (JsonNode)o;
        }).ToArray());

    private static JsonArray Categories(IReadOnlyList<CategoryInfo> categories, SnowSettings settings) =>
        new(categories.Select(c => (JsonNode)Category(c, settings)).ToArray());

    private static JsonObject Category(CategoryInfo c, SnowSettings settings)
    {
        var o = new JsonObject { ["sys_id"] = c.SysId, ["title"] = c.Title };
        if (c.Description is not null)
        {
            o["description"] = HtmlText.ToPlain(c.Description, 500).Text;
        }

        if (c.Subcategories.Count > 0)
        {
            o["subcategories"] = c.Subcategories.Count;
        }

        o["url"] = SnowLinks.Category(settings, c.SysId);
        return o;
    }

    private static JsonObject Ref(Ref r, SnowSettings settings) =>
        new() { ["sys_id"] = r.SysId, ["title"] = r.Title, ["url"] = SnowLinks.Category(settings, r.SysId) };

    private static void Paging(JsonObject json, ItemPage page)
    {
        json["more"] = page.More;
        if (page.NextOffset is { } next)
        {
            json["next_offset"] = next;
        }
    }

    internal static JsonObject Schema(string? required, params (string Name, JsonObject Spec)[] properties)
    {
        var props = new JsonObject();
        foreach (var (name, spec) in properties)
        {
            props[name] = spec;
        }

        var schema = new JsonObject { ["type"] = "object", ["properties"] = props, ["additionalProperties"] = false };
        if (required is not null)
        {
            schema["required"] = new JsonArray(required);
        }

        return schema;
    }

    internal static JsonObject Text(string description) => new() { ["type"] = "string", ["description"] = description };

    internal static JsonObject Number(string description) => new() { ["type"] = "integer", ["description"] = description };
}
