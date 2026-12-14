using System.Globalization;
using System.Text.Json;
using SnowMcp.Core.Catalog;

namespace SnowMcp.Core.Tools;

/// <summary>Validated access to tool arguments (design D8). Messages are quoted in the spec catalog-read.</summary>
public sealed class ToolArgs(IReadOnlyDictionary<string, JsonElement>? args)
{
    public const string QueryLength = "query must have 2 to 100 characters.";
    public const string LimitRange = "limit must be between 1 and 50.";
    public const string OffsetRange = "offset must be 0 or more.";

    private readonly IReadOnlyDictionary<string, JsonElement> _args = args ?? new Dictionary<string, JsonElement>();

    public static string UnknownArgument(string name) => $"Unknown argument: {name}.";

    public static string NotText(string name) => $"{name} must be a text.";

    public static string NotNumber(string name) => $"{name} must be a whole number.";

    public void RejectUnknown(IReadOnlyCollection<string> known)
    {
        foreach (var name in _args.Keys.Order(StringComparer.Ordinal))
        {
            if (!known.Contains(name))
            {
                throw new ToolArgumentException(UnknownArgument(name));
            }
        }
    }

    public string? OptionalText(string name)
    {
        if (!_args.TryGetValue(name, out var v) || v.ValueKind == JsonValueKind.Null)
        {
            return null;
        }

        return v.ValueKind == JsonValueKind.String ? v.GetString() : throw new ToolArgumentException(NotText(name));
    }

    /// <summary>An optional JSON object argument; missing gives an empty one.</summary>
    public Dictionary<string, JsonElement> Values(string name, string notObject)
    {
        if (!_args.TryGetValue(name, out var v) || v.ValueKind == JsonValueKind.Null)
        {
            return new Dictionary<string, JsonElement>(StringComparer.Ordinal);
        }

        return v.ValueKind == JsonValueKind.Object
            ? v.EnumerateObject().ToDictionary(p => p.Name, p => p.Value.Clone(), StringComparer.Ordinal)
            : throw new ToolArgumentException(notObject);
    }

    public bool Flag(string name)
    {
        if (!_args.TryGetValue(name, out var v) || v.ValueKind == JsonValueKind.Null)
        {
            return false;
        }

        return v.ValueKind switch
        {
            JsonValueKind.True => true,
            JsonValueKind.False => false,
            JsonValueKind.String when v.GetString() is "true" => true,
            JsonValueKind.String when v.GetString() is "false" => false,
            _ => throw new ToolArgumentException($"{name} must be true or false."),
        };
    }

    public string Query()
    {
        var q = OptionalText("query")?.Trim();
        return q is { Length: >= 2 and <= 100 } ? q : throw new ToolArgumentException(QueryLength);
    }

    public string? OptionalSysId(string name)
    {
        var v = OptionalText(name);
        return v is null || SysIds.IsValid(v) ? v : throw new ToolArgumentException(SysIds.BadSysId);
    }

    public string SysId(string name) =>
        OptionalSysId(name) ?? throw new ToolArgumentException(SysIds.BadSysId);

    public int Number(string name, int fallback, int min, int max, string rangeMessage)
    {
        if (!_args.TryGetValue(name, out var v) || v.ValueKind == JsonValueKind.Null)
        {
            return fallback;
        }

        int n;
        if (v.ValueKind == JsonValueKind.Number && v.TryGetInt32(out var i))
        {
            n = i;
        }
        else if (v.ValueKind == JsonValueKind.String && int.TryParse(v.GetString(), NumberStyles.Integer, CultureInfo.InvariantCulture, out var s))
        {
            // Some clients send numbers as strings.
            n = s;
        }
        else
        {
            throw new ToolArgumentException(NotNumber(name));
        }

        return n >= min && n <= max ? n : throw new ToolArgumentException(rangeMessage);
    }
}
