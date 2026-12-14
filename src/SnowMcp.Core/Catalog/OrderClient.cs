using System.Text.Json;
using System.Text.Json.Nodes;
using SnowMcp.Core.Session;

namespace SnowMcp.Core.Catalog;

public sealed record OrderPlaced(string Number, string SysId);

/// <summary>ServiceNow answered <c>order_now</c> with an error; the message goes to the assistant as data.</summary>
public sealed class OrderRefusedException : Exception
{
    public OrderRefusedException()
    {
    }

    public OrderRefusedException(string message)
        : base(message)
    {
    }

    public OrderRefusedException(string message, Exception inner)
        : base(message, inner)
    {
    }
}

/// <summary><c>order_now</c> of one item, quantity 1, no cart (spec catalog-ordering, design D2 of add-ordering-and-requests).</summary>
public sealed class OrderClient(ISnowApi api)
{
    public const int MaxMessage = 500;

    public static string OrderPath(string itemId) => $"{CatalogClient.Base}/items/{itemId}/order_now";

    public static string Body(IReadOnlyDictionary<string, string> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var variables = new JsonObject();
        foreach (var (name, value) in values)
        {
            variables[name] = value;
        }

        return new JsonObject { ["sysparm_quantity"] = "1", ["variables"] = variables }.ToJsonString();
    }

    public static string Refused(int status, string? message) =>
        message is null ? $"ServiceNow refused the order (HTTP {status})." : $"ServiceNow refused the order (HTTP {status}): {message}";

    public async Task<OrderPlaced> OrderAsync(string itemId, IReadOnlyDictionary<string, string> values, CancellationToken ct)
    {
        SysIds.Check(itemId);
        var response = await api.PostAsync(OrderPath(itemId), Body(values), ct).ConfigureAwait(false);
        if (response.Status is < 200 or > 299)
        {
            throw new OrderRefusedException(Refused(response.Status, Message(response.Body)));
        }

        try
        {
            using var doc = JsonDocument.Parse(response.Body);
            var r = CatalogClient.Result(doc);
            var number = JsonRead.Str(r, "request_number") ?? JsonRead.Str(r, "number");
            var sysId = JsonRead.Str(r, "request_id") ?? JsonRead.Str(r, "sys_id");
            return number is not null && SysIds.IsValid(sysId)
                ? new OrderPlaced(number, sysId!)
                : throw new SessionException(CatalogErrors.NotJson("the order") + " Check snow_list_my_requests before ordering again.");
        }
        catch (JsonException ex)
        {
            throw new SessionException(CatalogErrors.NotJson("the order") + " Check snow_list_my_requests before ordering again.", ex);
        }
    }

    /// <summary><c>error.message</c> and <c>error.detail</c>, at most 500 characters.</summary>
    private static string? Message(string body)
    {
        try
        {
            using var doc = JsonDocument.Parse(body);
            if (doc.RootElement.ValueKind != JsonValueKind.Object || !doc.RootElement.TryGetProperty("error", out var e))
            {
                return null;
            }

            var message = JsonRead.Str(e, "message");
            var detail = JsonRead.Str(e, "detail");
            var text = message is null ? detail : detail is null || detail == message ? message : $"{message} – {detail}";
            return text is null ? null : text.Length > MaxMessage ? text[..MaxMessage] : text;
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
