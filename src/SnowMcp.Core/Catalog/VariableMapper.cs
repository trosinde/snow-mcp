using System.Text.Json;

namespace SnowMcp.Core.Catalog;

/// <summary>Maps the <c>variables</c> of an item answer onto <see cref="CatalogVariable"/> (design D6).</summary>
public static class VariableMapper
{
    private static readonly Dictionary<int, string> Types = new()
    {
        [1] = "yes_no",
        [2] = "multi_line_text",
        [3] = "multiple_choice",
        [4] = "numeric_scale",
        [5] = "select_box",
        [6] = "single_line_text",
        [7] = "checkbox",
        [8] = "reference",
        [9] = "date",
        [10] = "date_time",
        [11] = "label",
        [12] = "break",
        [14] = "macro",
        [15] = "ui_page",
        [16] = "wide_single_line_text",
        [17] = "macro_with_label",
        [18] = "lookup_select_box",
        [19] = "container_start",
        [20] = "container_end",
        [21] = "list_collector",
        [22] = "lookup_multiple_choice",
        [23] = "html",
        [24] = "container_split",
        [25] = "masked",
        [26] = "email",
        [27] = "url",
        [28] = "ip_address",
        [29] = "duration",
        [31] = "requested_for",
        [32] = "rich_text_label",
        [33] = "attachment",
    };

    private static readonly HashSet<string> NoInput =
        ["label", "break", "macro", "ui_page", "macro_with_label", "container_start", "container_end", "container_split", "rich_text_label", "formatter"];

    public static IReadOnlyList<CatalogVariable> Map(JsonElement item)
    {
        var raw = JsonRead.Array(item, "variables").ToList();
        var result = new List<CatalogVariable>();
        for (var i = 0; i < raw.Count; i++)
        {
            var v = Map1(raw[i]);
            if (v.Type == "container_start" && v.Fields.Count == 0)
            {
                // Flat list: a container whose end follows at once, or that ends the list, shows no fields.
                var next = i + 1 < raw.Count ? Map1(raw[i + 1]) : null;
                if (next is null || next.Type == "container_end" || HasEmptyChildren(raw[i]))
                {
                    v = v with { FieldsNotReadable = true };
                }
            }

            result.Add(v);
        }

        return result;
    }

    private static bool HasEmptyChildren(JsonElement v) =>
        v.TryGetProperty("children", out var c) && c.ValueKind == JsonValueKind.Array && c.GetArrayLength() == 0;

    private static CatalogVariable Map1(JsonElement v)
    {
        var (type, code) = TypeOf(v);
        var children = JsonRead.Array(v, "children").Select(Map1).ToList();
        var isSet = v.TryGetProperty("children", out var c) && c.ValueKind == JsonValueKind.Array;
        if (isSet && type is not "container_start")
        {
            type = "container_start";
        }

        return new CatalogVariable(
            Name: JsonRead.Str(v, "name"),
            Label: JsonRead.Str(v, "label") ?? JsonRead.Str(v, "question_text"),
            Type: type,
            TypeCode: code,
            Mandatory: JsonRead.Bool(v, "mandatory"),
            Input: !NoInput.Contains(type),
            HelpText: JsonRead.Str(v, "help_text") ?? JsonRead.Str(v, "instructions"),
            Choices: JsonRead.Array(v, "choices")
                .Select(ch => new VariableChoice(JsonRead.Str(ch, "value"), JsonRead.Str(ch, "label") ?? JsonRead.Str(ch, "text")))
                .ToList(),
            ReferenceTable: type is "reference" or "list_collector" or "requested_for"
                ? JsonRead.Str(v, "reference") ?? JsonRead.Str(v, "list_table") ?? (type == "requested_for" ? "sys_user" : null)
                : null,
            FieldsNotReadable: isSet && children.Count == 0,
            Fields: children);
    }

    private static (string Type, string? Code) TypeOf(JsonElement v)
    {
        var raw = JsonRead.Str(v, "type");
        if (JsonRead.Int(raw) is { } n)
        {
            return Types.TryGetValue(n, out var name) ? (name, null) : ("unknown", raw);
        }

        // Some answers carry a name instead of the code.
        return raw is null ? ("unknown", null) : (raw.ToLowerInvariant().Replace(' ', '_').Replace('/', '_'), null);
    }
}
