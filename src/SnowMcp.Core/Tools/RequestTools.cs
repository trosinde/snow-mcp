using System.Text.Json.Nodes;
using SnowMcp.Core.Catalog;

namespace SnowMcp.Core.Tools;

/// <summary>Own requests and people (specs my-requests and people-lookup).</summary>
public static class RequestTools
{
    public const string Hidden = "(hidden)";
    public const int DefaultLimit = 20;

    public static IReadOnlyList<ToolDefinition> All { get; } =
    [
        new(
            "snow_get_request",
            "Read an own request",
            "Reads one of the user's own catalog requests by REQ number, RITM number or request sys_id: state, items with their stage and the approvals inside ServiceNow, and the url.",
            CatalogTools.Schema("request", ("request", CatalogTools.Text("REQ or RITM number (for example REQ0010001) or the request sys_id."))),
            GetRequestAsync),
        new(
            "snow_list_my_requests",
            "List own requests",
            "Lists the user's own catalog requests, newest first: number, state, items and url. Open requests only unless include_closed is true.",
            CatalogTools.Schema(
                null,
                ("include_closed", new JsonObject { ["type"] = "boolean", ["description"] = "Also list closed requests, default false." }),
                ("limit", CatalogTools.Number("Requests per page, 1 to 50, default 20.")),
                ("offset", CatalogTools.Number("Requests to skip, default 0; use next_offset of the previous answer."))),
            ListAsync),
        new(
            "snow_find_user",
            "Find a person",
            "Finds at most 10 active people by name or e-mail start, for reference variables of a catalog form (for example 'Requested for' or 'Manager'). Returns sys_id, name, e-mail and department.",
            CatalogTools.Schema("query", ("query", CatalogTools.Text("Part of the name or the start of the e-mail, 2 to 80 characters."))),
            FindUserAsync),
    ];

    private static async Task<ToolOutput> GetRequestAsync(ToolInvocation call)
    {
        var request = call.Args.OptionalText("request")?.Trim();
        if (!RequestIds.IsValid(request))
        {
            throw new ToolArgumentException(RequestIds.BadRequest);
        }

        var info = await new RequestClient(call.Api).RequestAsync(request!, call.CancellationToken).ConfigureAwait(false);
        call.LogSysId = info.SysId;
        var json = Request(info, call, withApprovals: true);
        return new ToolOutput(json, 1);
    }

    private static async Task<ToolOutput> ListAsync(ToolInvocation call)
    {
        var a = call.Args;
        var includeClosed = a.Flag("include_closed");
        var limit = a.Number("limit", DefaultLimit, 1, CatalogTools.MaxLimit, ToolArgs.LimitRange);
        var offset = a.Number("offset", 0, 0, int.MaxValue, ToolArgs.OffsetRange);
        var requests = await new RequestClient(call.Api).MyRequestsAsync(includeClosed, limit, offset, call.CancellationToken).ConfigureAwait(false);
        var json = new JsonObject { ["requests"] = new JsonArray([.. requests.Select(r => (JsonNode)Request(r, call, withApprovals: false))]) };
        var more = requests.Count >= limit;
        json["more"] = more;
        if (more)
        {
            json["next_offset"] = offset + requests.Count;
        }

        return new ToolOutput(json, requests.Count);
    }

    private static async Task<ToolOutput> FindUserAsync(ToolInvocation call)
    {
        var query = call.Args.OptionalText("query")?.Trim() ?? "";
        if (query.Length is < 2 or > 80)
        {
            throw new ToolArgumentException(PeopleQuery.BadLength);
        }

        try
        {
            PeopleQuery.Check(query);
        }
        catch (ArgumentException)
        {
            throw new ToolArgumentException(PeopleQuery.BadQuery);
        }

        var people = await new RequestClient(call.Api).FindPeopleAsync(query, call.CancellationToken).ConfigureAwait(false);
        var json = new JsonObject
        {
            ["people"] = new JsonArray([.. people.Select(p => (JsonNode)new JsonObject
            {
                ["sys_id"] = p.SysId,
                ["name"] = p.Name,
                ["email"] = p.Email,
                ["department"] = p.Department,
            })]),
        };
        return new ToolOutput(json, people.Count);
    }

    private static JsonObject Request(RequestInfo r, ToolInvocation call, bool withApprovals)
    {
        var json = new JsonObject
        {
            ["number"] = r.Number,
            ["sys_id"] = r.SysId,
            ["state"] = r.State,
            ["opened_at"] = r.OpenedAt,
        };
        if (withApprovals)
        {
            json["requested_for"] = r.RequestedFor;
        }

        json["url"] = SnowLinks.Request(call.Settings, r.SysId);
        json["items"] = withApprovals
            ? new JsonArray([.. r.Items.Select(i => (JsonNode)new JsonObject
            {
                ["number"] = i.Number,
                ["item"] = ItemName(i, call),
                ["state"] = i.State,
                ["stage"] = i.Stage,
                ["approvals"] = new JsonArray([.. i.Approvals.Select(a => (JsonNode)new JsonObject { ["approver"] = a.Approver, ["state"] = a.State })]),
            })])
            : new JsonArray([.. r.Items.Select(i => (JsonNode?)ItemName(i, call))]);
        return json;
    }

    /// <summary>Item name, or "(hidden)" when Read is blocked for the catalog item.</summary>
    private static string? ItemName(RequestItem i, ToolInvocation call) =>
        i.CatItemId is { } catItem && SysIds.IsValid(catItem) && !call.Filter.CanSeeItem(catItem) ? Hidden : i.ItemName;
}
