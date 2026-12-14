using System.Text.Json.Nodes;
using SnowMcp.Core.Approval;
using SnowMcp.Core.Catalog;
using SnowMcp.Core.Permissions;
using SnowMcp.Core.Session;

namespace SnowMcp.Core.Tools;

/// <summary><c>snow_order_item</c> (spec catalog-ordering, design D2/D4 of add-ordering-and-requests).</summary>
public static class OrderTools
{
    public const string ApprovalNotNeeded = "not needed";
    public const string ApprovedInManager = "approved in Snow MCP Manager";
    public const string ServiceNowApprovals = "Approvals in ServiceNow may still be needed.";
    public const string VariablesNotObject = "variables must be an object of variable names and values.";

    public const string OutcomeUnknown =
        "No answer from the session service. The order may have been placed – check snow_list_my_requests before ordering again.";

    public static string Blocked(string item, string rule) => $"Ordering {item} is blocked in Snow MCP Manager ({rule}).";

    public static string NotOrderableHere(string item, string reason, string? url) =>
        $"{item} cannot be ordered here: {reason}. Order it in ServiceNow: {url}";

    public static IReadOnlyList<ToolDefinition> All { get; } =
    [
        new(
            "snow_order_item",
            "Order a catalog item",
            "Orders one piece of a catalog item with its form variables, as the user. Read the item with snow_get_item first and fill its variables. The user's rules in Snow MCP Manager apply: blocked items are refused, 'Ask' items open an approval window. Returns the REQ number and the request url. Never repeat an order whose outcome is unknown.",
            new JsonObject
            {
                ["type"] = "object",
                ["properties"] = new JsonObject
                {
                    ["sys_id"] = CatalogTools.Text("Item sys_id (32 hexadecimal characters)."),
                    ["variables"] = new JsonObject
                    {
                        ["type"] = "object",
                        ["description"] = "Form variables by name, values as text, number or true/false; reference variables take a sys_id (see snow_find_user).",
                        ["additionalProperties"] = new JsonObject(),
                    },
                },
                ["required"] = new JsonArray("sys_id"),
                ["additionalProperties"] = false,
            },
            OrderAsync) { ReadOnly = false },
    ];

    private static async Task<ToolOutput> OrderAsync(ToolInvocation call)
    {
        var id = call.Args.SysId("sys_id");
        var variables = call.Args.Values("variables", VariablesNotObject);
        call.LogSysId = id;
        var ct = call.CancellationToken;

        var item = await call.Catalog.ItemAsync(id, ct).ConfigureAwait(false);
        var summary = new ItemSummary(item.SysId, item.Name, item.ShortDescription, item.Catalogs, item.Categories, item.Price);
        var batch = CacheBatch.Of(items: [summary]);
        call.Cache.Store(batch);
        call.Filter.Learn(batch);
        await call.Filter.PlaceItemsAsync([summary], ct, always: true).ConfigureAwait(false);
        if (!call.Filter.CanSeeItem(id))
        {
            throw new SessionException(CatalogErrors.ItemNotFound(id));
        }

        var name = item.Name ?? id;
        var itemUrl = SnowLinks.Item(call.Settings, id);
        var check = VariableCheck.Run(item.Variables, variables);
        if (check.NotOrderableReason is { } reason)
        {
            call.LogResult = ToolResult.Refused;
            throw new SessionException(NotOrderableHere(name, reason, itemUrl));
        }

        if (!check.Ok)
        {
            call.LogResult = ToolResult.Refused;
            throw new SessionException(check.Message);
        }

        var effective = call.Filter.Resolver.Item(id);
        call.LogRule = effective.OrderRuleText;
        if (effective.Order == Access.Blocked)
        {
            call.LogResult = ToolResult.Blocked;
            throw new SessionException(Blocked(name, effective.OrderRuleText));
        }

        var approval = ApprovalNotNeeded;
        if (effective.Order == Access.Ask)
        {
            var outcome = call.Approvals is null
                ? ApprovalOutcome.ManagerUnavailable
                : await call.Approvals.RequestAsync(await RequestAsync(call, item, check, effective).ConfigureAwait(false), ct).ConfigureAwait(false);
            if (outcome != ApprovalOutcome.Approved)
            {
                // Only Denied and TimedOut went through the approval window; without the Manager none was shown.
                call.LogAsked = outcome is ApprovalOutcome.Denied or ApprovalOutcome.TimedOut;
                call.LogResult = outcome switch
                {
                    ApprovalOutcome.Denied => ToolResult.Denied,
                    ApprovalOutcome.TimedOut => ToolResult.TimedOut,
                    _ => ToolResult.Error,
                };
                throw new SessionException(ApprovalTexts.Of(outcome, call.Approvals?.Timeout ?? TimeSpan.FromMinutes(2)));
            }

            call.LogAsked = true;
            approval = ApprovedInManager;
        }

        OrderPlaced placed;
        try
        {
            placed = await new OrderClient(call.Api).OrderAsync(id, check.Values, ct).ConfigureAwait(false);
        }
        catch (OrderOutcomeUnknownException ex)
        {
            call.LogResult = ToolResult.Error;
            throw new SessionException(OutcomeUnknown, ex);
        }
        catch (OrderRefusedException ex)
        {
            call.LogResult = ToolResult.Refused;
            throw new SessionException(ex.Message, ex);
        }

        call.LogResult = ToolResult.Ordered;
        call.LogRequest = placed.Number;
        call.LogRequestSysId = placed.SysId;
        var json = new JsonObject
        {
            ["number"] = placed.Number,
            ["sys_id"] = placed.SysId,
            ["url"] = SnowLinks.Request(call.Settings, placed.SysId),
            ["item"] = new JsonObject { ["sys_id"] = id, ["name"] = name, ["url"] = itemUrl },
            ["approval"] = approval,
            ["note"] = ServiceNowApprovals,
        };
        return new ToolOutput(json, 1);
    }

    /// <summary>The approval request for the Manager (design D4).</summary>
    internal static async Task<ApprovalRequest> RequestAsync(ToolInvocation call, ItemDetail item, VariableCheckResult check, Effective effective)
    {
        var people = new RequestClient(call.Api);
        var names = new Dictionary<string, string?>(StringComparer.Ordinal);
        async Task<string?> NameOf(string sysId)
        {
            if (!names.TryGetValue(sysId, out var n) && names.Count < RequestClient.MaxNameLookups)
            {
                names[sysId] = n = await people.PersonNameAsync(sysId, call.CancellationToken).ConfigureAwait(false);
            }

            return n;
        }

        var values = new List<FormValue>();
        foreach (var v in VariableCheck.Inputs(item.Variables))
        {
            if (v.Name is not { } varName || !check.Values.TryGetValue(varName, out var value))
            {
                continue;
            }

            var shown = v.Choices.FirstOrDefault(c => c.Value == value)?.Label ?? value;
            if (VariableCheck.IsRequestedFor(v) || (v.Type == "reference" && v.ReferenceTable == "sys_user"))
            {
                shown = await NameOf(value).ConfigureAwait(false) ?? value;
            }

            values.Add(new FormValue(string.IsNullOrWhiteSpace(v.Label) ? varName : v.Label, shown));
        }

        var person = check.RequestedForId is { } rf ? await NameOf(rf).ConfigureAwait(false) ?? rf : "you";
        return new ApprovalRequest
        {
            Client = call.Client ?? "",
            Tool = "snow_order_item",
            ItemSysId = item.SysId,
            ItemName = item.Name ?? item.SysId,
            ItemUrl = SnowLinks.Item(call.Settings, item.SysId),
            CatalogPath = CatalogPath(call.Filter.Resolver.Tree, item),
            Rule = effective.OrderRuleText,
            Person = person,
            Price = item.Price,
            Values = values,
        };
    }

    /// <summary>Catalog and category titles of the first known path, or "Place in the catalog unknown".</summary>
    internal static string CatalogPath(CatalogTree tree, ItemDetail item)
    {
        foreach (var categoryId in tree.CategoriesOf(item.SysId).Order(StringComparer.Ordinal))
        {
            if (tree.Chain(categoryId) is { Count: > 0 } chain)
            {
                var titles = chain.Select(c => c.Title ?? c.SysId).Reverse().ToList();
                var catalogId = chain[^1].CatalogId;
                if (catalogId is not null && (tree.CatalogTitle(catalogId) ?? item.Catalogs.FirstOrDefault(c => c.SysId == catalogId)?.Title) is { } catalog)
                {
                    titles.Insert(0, catalog);
                }

                return string.Join(" / ", titles);
            }
        }

        return Reasons.UnknownPlace;
    }
}
