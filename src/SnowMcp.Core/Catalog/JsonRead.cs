using System.Globalization;
using System.Text.Json;

namespace SnowMcp.Core.Catalog;

/// <summary>Tolerant reading of ServiceNow JSON: missing or odd fields become null, never an exception.</summary>
internal static class JsonRead
{
    public static string? Str(JsonElement obj, string name)
    {
        if (obj.ValueKind != JsonValueKind.Object || !obj.TryGetProperty(name, out var v))
        {
            return null;
        }

        return Text(v);
    }

    public static string? Text(JsonElement v) => v.ValueKind switch
    {
        JsonValueKind.String => NullIfEmpty(v.GetString()),
        JsonValueKind.Number => v.GetRawText(),
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        JsonValueKind.Object => Str(v, "display_value") ?? Str(v, "value") ?? Str(v, "title") ?? Str(v, "name"),
        _ => null,
    };

    /// <summary>The raw value of a field read with <c>sysparm_display_value=all</c> (<c>{value, display_value}</c>).</summary>
    public static string? Raw(JsonElement obj, string name)
    {
        if (obj.ValueKind != JsonValueKind.Object || !obj.TryGetProperty(name, out var v))
        {
            return null;
        }

        return v.ValueKind == JsonValueKind.Object ? Str(v, "value") : Text(v);
    }

    public static bool Bool(JsonElement obj, string name) =>
        obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(name, out var v)
        && (v.ValueKind == JsonValueKind.True || (v.ValueKind == JsonValueKind.String && string.Equals(v.GetString(), "true", StringComparison.OrdinalIgnoreCase)));

    public static IEnumerable<JsonElement> Array(JsonElement obj, string name) =>
        obj.ValueKind == JsonValueKind.Object && obj.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Array
            ? v.EnumerateArray()
            : [];

    /// <summary>A reference as object (<c>sys_id</c>, <c>title</c>/<c>name</c>), as <c>{value, display_value}</c> or as a bare <c>sys_id</c> string.</summary>
    public static Ref? ToRef(JsonElement v)
    {
        switch (v.ValueKind)
        {
            case JsonValueKind.String when NullIfEmpty(v.GetString()) is { } id:
                return new Ref(id, null);
            case JsonValueKind.Object:
                var sysId = Str(v, "sys_id") ?? Str(v, "value");
                if (sysId is null)
                {
                    return null;
                }

                return new Ref(sysId, Str(v, "title") ?? Str(v, "name") ?? Str(v, "display_value"));
            default:
                return null;
        }
    }

    public static IReadOnlyList<Ref> Refs(JsonElement obj, params string[] names)
    {
        var list = new List<Ref>();
        foreach (var name in names)
        {
            if (obj.ValueKind != JsonValueKind.Object || !obj.TryGetProperty(name, out var v))
            {
                continue;
            }

            if (v.ValueKind == JsonValueKind.Array)
            {
                list.AddRange(v.EnumerateArray().Select(ToRef).OfType<Ref>());
            }
            else if (ToRef(v) is { } one)
            {
                list.Add(one);
            }
        }

        return list.DistinctBy(r => r.SysId, StringComparer.Ordinal).ToList();
    }

    public static string? Price(JsonElement obj)
    {
        var price = Str(obj, "localized_price") ?? Str(obj, "price_display") ?? Str(obj, "price");
        if (price is null)
        {
            return null;
        }

        // ServiceNow sends "0" or "$0.00" for items without a price.
        var digits = new string(price.Where(char.IsDigit).ToArray());
        return digits.Length == 0 || digits.All(c => c == '0') ? null : price;
    }

    public static int? Int(string? text) =>
        int.TryParse(text, NumberStyles.Integer, CultureInfo.InvariantCulture, out var n) ? n : null;

    private static string? NullIfEmpty(string? s) => string.IsNullOrWhiteSpace(s) ? null : s;
}
