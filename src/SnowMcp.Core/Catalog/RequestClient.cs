using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using SnowMcp.Core.Session;

namespace SnowMcp.Core.Catalog;

public sealed record RequestApproval(string? Approver, string? State);

public sealed record RequestItem(string SysId, string? Number, string? CatItemId, string? ItemName, string? State, string? Stage, IReadOnlyList<RequestApproval> Approvals);

public sealed record RequestInfo(string SysId, string? Number, string? State, string? OpenedAt, string? RequestedFor)
{
    public IReadOnlyList<RequestItem> Items { get; init; } = [];
}

public sealed record PersonInfo(string SysId, string? Name, string? Email, string? Department);

/// <summary>
/// Own requests and people (specs my-requests and people-lookup, design D5/D6 of add-ordering-and-requests).
/// Encoded queries hold constants and values that passed <see cref="RequestIds"/> or <see cref="PeopleQuery"/> only.
/// </summary>
public sealed class RequestClient(ISnowApi api)
{
    public const string Table = "/api/now/table";
    public const int MaxItems = 20;
    public const int MaxPeople = 10;
    public const int MaxNameLookups = 5;

    /// <summary>ServiceNow's dynamic filter "Me".</summary>
    public const string Me = "DYNAMIC90d1921e5f510100a9ad2572f2b477fe";

    public const string Mine = "requested_for" + Me + "^ORopened_by" + Me;

    private const string RequestFields = "sys_id,number,request_state,opened_at,requested_for";

    public static string NotYours(string request) => $"Request {request} not found or not yours.";

    /// <summary>One own request by REQ number, RITM number or <c>sys_id</c>, with items and their approvals.</summary>
    public async Task<RequestInfo> RequestAsync(string request, CancellationToken ct)
    {
        string query;
        if (SysIds.IsValid(request))
        {
            query = $"sys_id={request}^{Mine}";
        }
        else if (RequestIds.IsRitm(request))
        {
            var ritm = $"number={request}^request.requested_for{Me}^ORrequest.opened_by{Me}";
            using var found = await GetAsync($"{Table}/sc_req_item?{Q(ritm)}&sysparm_fields=request&sysparm_display_value=all&sysparm_limit=1", ct).ConfigureAwait(false);
            var parent = CatalogClient.Results(found).Select(r => JsonRead.Raw(r, "request")).FirstOrDefault();
            if (!SysIds.IsValid(parent))
            {
                throw new SessionException(NotYours(request));
            }

            query = $"sys_id={parent}^{Mine}";
        }
        else
        {
            query = $"number={request}^{Mine}";
        }

        using var doc = await GetAsync($"{Table}/sc_request?{Q(query)}&sysparm_fields={RequestFields}&sysparm_display_value=all&sysparm_limit=1", ct).ConfigureAwait(false);
        var info = CatalogClient.Results(doc).Select(ToRequest).OfType<RequestInfo>().FirstOrDefault()
            ?? throw new SessionException(NotYours(request));
        var items = await ItemsAsync(info.SysId, ct).ConfigureAwait(false);
        var withApprovals = new List<RequestItem>();
        foreach (var item in items)
        {
            withApprovals.Add(item with { Approvals = await ApprovalsAsync(item.SysId, ct).ConfigureAwait(false) });
        }

        return info with { Items = withApprovals };
    }

    /// <summary>Own requests, newest first; open only unless <paramref name="includeClosed"/>.</summary>
    public async Task<IReadOnlyList<RequestInfo>> MyRequestsAsync(bool includeClosed, int limit, int offset, CancellationToken ct)
    {
        var query = Mine + (includeClosed ? "" : "^active=true") + "^ORDERBYDESCopened_at";
        var path = string.Create(CultureInfo.InvariantCulture,
            $"{Table}/sc_request?{Q(query)}&sysparm_fields={RequestFields}&sysparm_display_value=all&sysparm_limit={limit}&sysparm_offset={offset}");
        using var doc = await GetAsync(path, ct).ConfigureAwait(false);
        var requests = CatalogClient.Results(doc).Select(ToRequest).OfType<RequestInfo>().ToList();
        if (requests.Count == 0)
        {
            return requests;
        }

        var ids = string.Join(",", requests.Select(r => r.SysId));
        using var items = await GetAsync(
            $"{Table}/sc_req_item?{Q($"requestIN{ids}")}&sysparm_fields=sys_id,number,request,cat_item&sysparm_display_value=all&sysparm_limit={MaxItems * requests.Count}", ct)
            .ConfigureAwait(false);
        var byRequest = CatalogClient.Results(items)
            .GroupBy(i => JsonRead.Raw(i, "request") ?? "", StringComparer.Ordinal)
            .ToDictionary(g => g.Key, g => g.Select(ToItem).OfType<RequestItem>().ToList(), StringComparer.Ordinal);
        return requests.Select(r => r with { Items = byRequest.GetValueOrDefault(r.SysId) ?? [] }).ToList();
    }

    /// <summary>Active people whose name contains or whose e-mail starts with <paramref name="query"/>.</summary>
    public async Task<IReadOnlyList<PersonInfo>> FindPeopleAsync(string query, CancellationToken ct)
    {
        PeopleQuery.Check(query);
        var q = $"active=true^nameLIKE{query}^ORemailSTARTSWITH{query}";
        using var doc = await GetAsync($"{Table}/sys_user?{Q(q)}&sysparm_fields=sys_id,name,email,department&sysparm_display_value=true&sysparm_limit={MaxPeople}", ct)
            .ConfigureAwait(false);
        return CatalogClient.Results(doc)
            .Select(p => JsonRead.Str(p, "sys_id") is { } id && SysIds.IsValid(id)
                ? new PersonInfo(id, JsonRead.Str(p, "name"), JsonRead.Str(p, "email"), JsonRead.Str(p, "department"))
                : null)
            .OfType<PersonInfo>()
            .ToList();
    }

    /// <summary>Name of a person for the approval window; null when it cannot be read.</summary>
    public async Task<string?> PersonNameAsync(string sysId, CancellationToken ct)
    {
        if (!SysIds.IsValid(sysId))
        {
            return null;
        }

        try
        {
            using var doc = await GetAsync($"{Table}/sys_user/{sysId}?sysparm_fields=name", ct).ConfigureAwait(false);
            return JsonRead.Str(CatalogClient.Result(doc), "name");
        }
        catch (SessionException)
        {
            return null;
        }
    }

    private async Task<List<RequestItem>> ItemsAsync(string requestId, CancellationToken ct)
    {
        using var doc = await GetAsync(
            $"{Table}/sc_req_item?{Q($"request={requestId}^ORDERBYnumber")}&sysparm_fields=sys_id,number,cat_item,state,stage&sysparm_display_value=all&sysparm_limit={MaxItems}", ct)
            .ConfigureAwait(false);
        return CatalogClient.Results(doc).Select(ToItem).OfType<RequestItem>().ToList();
    }

    private async Task<IReadOnlyList<RequestApproval>> ApprovalsAsync(string itemId, CancellationToken ct)
    {
        using var doc = await GetAsync(
            $"{Table}/sysapproval_approver?{Q($"sysapproval={itemId}")}&sysparm_fields=approver,state&sysparm_display_value=true&sysparm_limit={MaxItems}", ct)
            .ConfigureAwait(false);
        return CatalogClient.Results(doc).Select(a => new RequestApproval(JsonRead.Str(a, "approver"), JsonRead.Str(a, "state"))).ToList();
    }

    private static RequestInfo? ToRequest(JsonElement r) =>
        JsonRead.Raw(r, "sys_id") is { } id && SysIds.IsValid(id)
            ? new RequestInfo(id, JsonRead.Str(r, "number"), JsonRead.Str(r, "request_state"), JsonRead.Str(r, "opened_at"), JsonRead.Str(r, "requested_for"))
            : null;

    private static RequestItem? ToItem(JsonElement i) =>
        JsonRead.Raw(i, "sys_id") is { } id && SysIds.IsValid(id)
            ? new RequestItem(id, JsonRead.Str(i, "number"), JsonRead.Raw(i, "cat_item"), JsonRead.Str(i, "cat_item"), JsonRead.Str(i, "state"), JsonRead.Str(i, "stage"), [])
            : null;

    private static string Q(string encodedQuery) => "sysparm_query=" + Uri.EscapeDataString(encodedQuery);

    private Task<JsonDocument> GetAsync(string path, CancellationToken ct) => CatalogClient.GetJsonAsync(api, path, "your requests", ct);
}

/// <summary>REQ and RITM numbers (spec my-requests).</summary>
public static partial class RequestIds
{
    public const string BadRequest = "request must be a REQ or RITM number or a sys_id.";

    public static bool IsValid(string? value) => SysIds.IsValid(value) || (value is not null && Number().IsMatch(value));

    public static bool IsRitm(string value) => value.StartsWith("RITM", StringComparison.Ordinal);

    [GeneratedRegex("^(REQ|RITM)[0-9]{7,12}$")]
    private static partial Regex Number();
}

/// <summary>People search text (spec people-lookup).</summary>
public static partial class PeopleQuery
{
    public const string BadQuery = "query may contain letters, digits, spaces and . - ' @ _ only.";
    public const string BadLength = "query must have 2 to 80 characters.";

    public static void Check(string query)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (query.Length is < 2 or > 80)
        {
            throw new ArgumentException(BadLength, nameof(query));
        }

        if (!Allowed().IsMatch(query))
        {
            throw new ArgumentException(BadQuery, nameof(query));
        }
    }

    [GeneratedRegex(@"^[\p{L}\p{M}0-9 .'@_-]+$")]
    private static partial Regex Allowed();
}
