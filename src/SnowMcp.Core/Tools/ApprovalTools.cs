using System.Globalization;
using System.Text.Json.Nodes;
using SnowMcp.Core.Catalog;

namespace SnowMcp.Core.Tools;

/// <summary>Approvals waiting for the user (spec pending-approvals).</summary>
public static class ApprovalTools
{
    public const int DefaultLimit = 20;

    public static IReadOnlyList<ToolDefinition> All { get; } =
    [
        new(
            "snow_list_my_approvals",
            "List my pending approvals",
            "Lists the approvals waiting for the user in ServiceNow, including approvals delegated to the user, newest first: what is to be approved, age, due date and a url that opens the approval with Approve and Reject. Catalog approvals also show item, for whom, opened by, price and form values. Times are UTC. Read-only: approving and rejecting happen in ServiceNow.",
            CatalogTools.Schema(
                null,
                ("since", CatalogTools.Text("Only approvals created at or after this: a date like 2026-12-14 (from 00:00 UTC) or a UTC time like 2026-12-14T08:00:00Z.")),
                ("limit", CatalogTools.Number("Approvals per page, 1 to 50, default 20.")),
                ("offset", CatalogTools.Number("Approvals to skip, default 0; use next_offset of the previous answer."))),
            ListAsync),
    ];

    private static async Task<ToolOutput> ListAsync(ToolInvocation call)
    {
        var a = call.Args;
        string? since = null;
        if (a.OptionalText("since")?.Trim() is { Length: > 0 } text)
        {
            try
            {
                since = SinceFilter.ToQuery(text);
            }
            catch (ArgumentException)
            {
                throw new ToolArgumentException(SinceFilter.BadSince);
            }
        }

        var limit = a.Number("limit", DefaultLimit, 1, CatalogTools.MaxLimit, ToolArgs.LimitRange);
        var offset = a.Number("offset", 0, 0, int.MaxValue, ToolArgs.OffsetRange);
        var approvals = await new ApprovalClient(call.Api, call.Time).PendingAsync(since, limit, offset, call.CancellationToken).ConfigureAwait(false);
        var now = call.Time.GetUtcNow();
        var json = new JsonObject { ["approvals"] = new JsonArray([.. approvals.Select(p => (JsonNode)Entry(p, call, now))]) };
        var more = approvals.Count >= limit;
        json["more"] = more;
        if (more)
        {
            json["next_offset"] = offset + approvals.Count;
        }

        return new ToolOutput(json, approvals.Count);
    }

    private static JsonObject Entry(PendingApproval p, ToolInvocation call, DateTimeOffset now)
    {
        var hidden = p.CatItemId is { } catItem && SysIds.IsValid(catItem) && !call.Filter.CanSeeItem(catItem);
        var json = new JsonObject
        {
            ["sys_id"] = p.SysId,
            ["type"] = p.Type,
            ["document"] = hidden ? p.Number : p.Document,
            ["created"] = p.Created?.ToString(SinceFilter.QueryFormat, CultureInfo.InvariantCulture),
            ["age_days"] = p.Created is { } created ? Math.Max(0, (int)Math.Floor((now - created).TotalDays)) : null,
        };
        Add(json, "due_date", p.DueDate);
        Add(json, "on_behalf_of", p.OnBehalfOf);
        json["url"] = SnowLinks.Approval(call.Settings, p.SysId);
        Add(json, "number", p.Number);
        Add(json, "item", hidden ? RequestTools.Hidden : p.ItemName);
        Add(json, "requested_for", p.RequestedFor);
        Add(json, "opened_by", p.OpenedBy);
        if (!hidden)
        {
            Add(json, "short_description", p.ShortDescription);
        }

        Add(json, "price", p.Price);
        if (!hidden && p.Values is { } values)
        {
            json["values"] = new JsonArray([.. values.Select(v => (JsonNode)new JsonObject { ["label"] = v.Label, ["value"] = v.Value })]);
        }

        return json;
    }

    private static void Add(JsonObject json, string name, string? value)
    {
        if (value is not null)
        {
            json[name] = value;
        }
    }
}
