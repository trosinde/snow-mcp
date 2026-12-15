using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;
using SnowMcp.Core.Session;

namespace SnowMcp.Core.Catalog;

public sealed record ApprovalValue(string Label, string Value);

/// <summary>One pending approval; the detail fields stay null when they could not be read.</summary>
public sealed record PendingApproval(string SysId, string? Type, string? Document, string? DocumentId, DateTimeOffset? Created, string? DueDate, string? OnBehalfOf)
{
    public string? Number { get; init; }

    public string? CatItemId { get; init; }

    public string? ItemName { get; init; }

    public string? RequestedFor { get; init; }

    public string? OpenedBy { get; init; }

    public string? ShortDescription { get; init; }

    public string? Price { get; init; }

    public IReadOnlyList<ApprovalValue>? Values { get; init; }
}

/// <summary>
/// Approvals waiting for the user (spec pending-approvals, design D1/D2 of add-pending-approvals). Encoded queries
/// hold constants, <c>sys_id</c>s checked by <see cref="SysIds"/> and a <see cref="SinceFilter"/> value only.
/// </summary>
public sealed class ApprovalClient(ISnowApi api, TimeProvider time)
{
    public const string Table = RequestClient.Table;
    public const int MaxDelegations = 50;
    public const int MaxValuesPerItem = 100;

    /// <summary>Type of a masked (password) catalog variable.</summary>
    public const string MaskedType = "25";

    public const string RequestItemTable = "sc_req_item";
    public const string RequestTable = "sc_request";

    private const string Me = RequestClient.Me;

    /// <summary>People who delegated their approvals to the user and whose delegation is active now.</summary>
    public async Task<IReadOnlyList<string>> DelegatorsAsync(CancellationToken ct)
    {
        using var doc = await GetAsync(
            $"{Table}/sys_user_delegate?{Q($"delegate{Me}^approvals=true")}&sysparm_fields=user,starts,ends&sysparm_display_value=false&sysparm_limit={MaxDelegations}", ct)
            .ConfigureAwait(false);
        var now = time.GetUtcNow();
        return CatalogClient.Results(doc)
            .Where(d => Within(JsonRead.Str(d, "starts"), JsonRead.Str(d, "ends"), now))
            .Select(d => JsonRead.Raw(d, "user"))
            .Where(SysIds.IsValid)
            .Select(id => id!)
            .Distinct(StringComparer.Ordinal)
            .ToList();
    }

    /// <summary>The encoded query of the approval list (design D1).</summary>
    public static string Query(IReadOnlyCollection<string> delegators, string? since)
    {
        var query = $"state=requested^approver{Me}";
        var ids = delegators.Where(SysIds.IsValid).ToList();
        if (ids.Count > 0)
        {
            query += "^ORapproverIN" + string.Join(",", ids);
        }

        if (since is not null)
        {
            query += "^sys_created_on>=" + since;
        }

        return query + "^ORDERBYDESCsys_created_on";
    }

    /// <summary>Upper bound of <see cref="CountAsync"/>; the tray shows "99+" above it.</summary>
    public const int MaxCount = 100;

    /// <summary>
    /// Number of approvals waiting for the user, own and delegated (tray "ServiceNow approvals (N)"): one list query with
    /// only <c>sys_id</c>, at most <see cref="MaxCount"/>.
    /// </summary>
    public async Task<int> CountAsync(CancellationToken ct)
    {
        var delegators = await DelegatorsAsync(ct).ConfigureAwait(false);
        var path = string.Create(CultureInfo.InvariantCulture,
            $"{Table}/sysapproval_approver?{Q(Query(delegators, null))}&sysparm_fields=sys_id&sysparm_display_value=false&sysparm_limit={MaxCount}");
        using var doc = await GetAsync(path, ct).ConfigureAwait(false);
        return CatalogClient.Results(doc).Count;
    }

    /// <summary>One page of pending approvals with their details.</summary>
    public async Task<IReadOnlyList<PendingApproval>> PendingAsync(string? since, int limit, int offset, CancellationToken ct)
    {
        var delegators = await DelegatorsAsync(ct).ConfigureAwait(false);
        var path = string.Create(CultureInfo.InvariantCulture,
            $"{Table}/sysapproval_approver?{Q(Query(delegators, since))}&sysparm_fields=sys_id,approver,source_table,document_id,sysapproval,sys_created_on,due_date&sysparm_display_value=all&sysparm_limit={limit}&sysparm_offset={offset}");
        List<PendingApproval> list;
        using (var doc = await GetAsync(path, ct).ConfigureAwait(false))
        {
            var others = delegators.ToHashSet(StringComparer.Ordinal);
            list = CatalogClient.Results(doc).Select(a => ToApproval(a, others)).OfType<PendingApproval>().ToList();
        }

        list = await WithItemsAsync(list, ct).ConfigureAwait(false);
        return await WithRequestsAsync(list, ct).ConfigureAwait(false);
    }

    private async Task<List<PendingApproval>> WithItemsAsync(List<PendingApproval> list, CancellationToken ct)
    {
        var ids = Ids(list, RequestItemTable);
        if (ids.Count == 0)
        {
            return list;
        }

        var items = await DetailsAsync(
            $"{Table}/{RequestItemTable}?{Q($"sys_idIN{string.Join(",", ids)}")}&sysparm_fields=sys_id,number,cat_item,requested_for,opened_by,short_description,price&sysparm_display_value=all&sysparm_limit={ids.Count}",
            ct).ConfigureAwait(false);
        var values = await ValuesAsync(ids, ct).ConfigureAwait(false);
        return list.Select(a => a.Type == RequestItemTable && a.DocumentId is { } id && items.TryGetValue(id, out var r)
                ? a with
                {
                    Number = JsonRead.Str(r, "number"),
                    CatItemId = JsonRead.Raw(r, "cat_item"),
                    ItemName = JsonRead.Str(r, "cat_item"),
                    RequestedFor = JsonRead.Str(r, "requested_for"),
                    OpenedBy = JsonRead.Str(r, "opened_by"),
                    ShortDescription = JsonRead.Str(r, "short_description"),
                    Price = JsonRead.Price(r),
                    Values = values?.GetValueOrDefault(id) ?? (values is null ? null : []),
                }
                : a)
            .ToList();
    }

    private async Task<List<PendingApproval>> WithRequestsAsync(List<PendingApproval> list, CancellationToken ct)
    {
        var ids = Ids(list, RequestTable);
        if (ids.Count == 0)
        {
            return list;
        }

        var requests = await DetailsAsync(
            $"{Table}/{RequestTable}?{Q($"sys_idIN{string.Join(",", ids)}")}&sysparm_fields=sys_id,number,requested_for,opened_by,price&sysparm_display_value=all&sysparm_limit={ids.Count}",
            ct).ConfigureAwait(false);
        return list.Select(a => a.Type == RequestTable && a.DocumentId is { } id && requests.TryGetValue(id, out var r)
                ? a with
                {
                    Number = JsonRead.Str(r, "number"),
                    RequestedFor = JsonRead.Str(r, "requested_for"),
                    OpenedBy = JsonRead.Str(r, "opened_by"),
                    Price = JsonRead.Price(r),
                }
                : a)
            .ToList();
    }

    /// <summary>Form values per RITM, masked and empty ones left out; null when they cannot be read.</summary>
    private async Task<Dictionary<string, List<ApprovalValue>>?> ValuesAsync(List<string> itemIds, CancellationToken ct)
    {
        const string Option = "sc_item_option.";
        const string Question = Option + "item_option_new.";
        try
        {
            using var doc = await GetAsync(
                $"{Table}/sc_item_option_mtom?{Q($"request_itemIN{string.Join(",", itemIds)}^ORDERBY{Option}order")}&sysparm_fields=request_item,{Question}question_text,{Question}type,{Option}value&sysparm_display_value=all&sysparm_limit={MaxValuesPerItem * itemIds.Count}",
                ct).ConfigureAwait(false);
            var byItem = new Dictionary<string, List<ApprovalValue>>(StringComparer.Ordinal);
            foreach (var v in CatalogClient.Results(doc))
            {
                if (JsonRead.Raw(v, "request_item") is not { } item
                    || JsonRead.Raw(v, Question + "type") == MaskedType
                    || JsonRead.Str(v, Question + "question_text") is not { } label
                    || JsonRead.Str(v, Option + "value") is not { } value)
                {
                    continue;
                }

                if (!byItem.TryGetValue(item, out var values))
                {
                    byItem[item] = values = [];
                }

                values.Add(new ApprovalValue(label, value));
            }

            return byItem;
        }
        catch (SessionException)
        {
            return null;
        }
    }

    /// <summary>Records by <c>sys_id</c>; empty when the detail call fails (the list stays, spec "Details not readable").</summary>
    private async Task<Dictionary<string, JsonElement>> DetailsAsync(string path, CancellationToken ct)
    {
        try
        {
            using var doc = await GetAsync(path, ct).ConfigureAwait(false);
            return CatalogClient.Results(doc)
                .Where(r => SysIds.IsValid(JsonRead.Raw(r, "sys_id")))
                .GroupBy(r => JsonRead.Raw(r, "sys_id")!, StringComparer.Ordinal)
                .ToDictionary(g => g.Key, g => g.First().Clone(), StringComparer.Ordinal);
        }
        catch (SessionException)
        {
            return [];
        }
    }

    private static List<string> Ids(IEnumerable<PendingApproval> list, string type) =>
        list.Where(a => a.Type == type && SysIds.IsValid(a.DocumentId)).Select(a => a.DocumentId!).Distinct(StringComparer.Ordinal).ToList();

    private static PendingApproval? ToApproval(JsonElement a, HashSet<string> delegators)
    {
        if (JsonRead.Raw(a, "sys_id") is not { } id || !SysIds.IsValid(id))
        {
            return null;
        }

        var approver = JsonRead.Raw(a, "approver");
        var onBehalfOf = approver is not null && delegators.Contains(approver) ? JsonRead.Str(a, "approver") : null;
        return new PendingApproval(
            id,
            JsonRead.Raw(a, "source_table"),
            JsonRead.Str(a, "sysapproval") ?? JsonRead.Str(a, "document_id"),
            JsonRead.Raw(a, "document_id"),
            ServiceNowTime(JsonRead.Raw(a, "sys_created_on")),
            JsonRead.Raw(a, "due_date"),
            onBehalfOf);
    }

    /// <summary>True when now lies between start and end; an empty bound is open, an unreadable one excludes the row.</summary>
    private static bool Within(string? starts, string? ends, DateTimeOffset now)
    {
        var from = starts is null ? DateTimeOffset.MinValue : ServiceNowTime(starts);
        var to = ends is null ? DateTimeOffset.MaxValue : ServiceNowTime(ends);
        return from is { } f && to is { } t && f <= now && now <= t;
    }

    /// <summary>A raw ServiceNow date-time (<c>yyyy-MM-dd HH:mm:ss</c>, UTC).</summary>
    public static DateTimeOffset? ServiceNowTime(string? text) =>
        DateTime.TryParseExact(text, SinceFilter.QueryFormat, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var t)
            ? new DateTimeOffset(t, TimeSpan.Zero)
            : null;

    private static string Q(string encodedQuery) => "sysparm_query=" + Uri.EscapeDataString(encodedQuery);

    private Task<JsonDocument> GetAsync(string path, CancellationToken ct) => CatalogClient.GetJsonAsync(api, path, "your approvals", ct);
}

/// <summary>The optional <c>since</c> of <c>snow_list_my_approvals</c> (spec pending-approvals, design D3).</summary>
public static partial class SinceFilter
{
    public const string BadSince = "since must be a date like 2026-12-14 or a UTC time like 2026-12-14T08:00:00Z.";

    public const string QueryFormat = "yyyy-MM-dd HH:mm:ss";

    /// <summary>The value for the encoded query, or an <see cref="ArgumentException"/> with <see cref="BadSince"/>.</summary>
    public static string ToQuery(string since)
    {
        ArgumentNullException.ThrowIfNull(since);
        var formats = new[] { "yyyy-MM-dd", "yyyy-MM-dd'T'HH:mm:ss'Z'" };
        if (!Shape().IsMatch(since)
            || !DateTime.TryParseExact(since, formats, CultureInfo.InvariantCulture, DateTimeStyles.AdjustToUniversal | DateTimeStyles.AssumeUniversal, out var t))
        {
            throw new ArgumentException(BadSince, nameof(since));
        }

        return t.ToString(QueryFormat, CultureInfo.InvariantCulture);
    }

    [GeneratedRegex(@"^[0-9]{4}-[0-9]{2}-[0-9]{2}(T[0-9]{2}:[0-9]{2}:[0-9]{2}Z)?$")]
    private static partial Regex Shape();
}
