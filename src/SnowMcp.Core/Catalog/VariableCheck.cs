using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace SnowMcp.Core.Catalog;

/// <summary>Result of <see cref="VariableCheck.Run"/>: values ready for <c>order_now</c>, or the reasons it may not go.</summary>
public sealed record VariableCheckResult(
    IReadOnlyDictionary<string, string> Values,
    IReadOnlyList<string> Problems,
    string? NotOrderableReason,
    string? RequestedForId)
{
    public bool Ok => Problems.Count == 0 && NotOrderableReason is null;

    public string Message => "Variables not valid: " + string.Join(" ", Problems);
}

/// <summary>
/// Checks the assistant's variables against the item form before anything is sent (spec catalog-ordering, design D3
/// of add-ordering-and-requests). Pure: no ServiceNow call.
/// </summary>
public static partial class VariableCheck
{
    public const int MaxText = 4000;

    private static readonly HashSet<string> ChoiceTypes = ["multiple_choice", "select_box", "lookup_select_box", "lookup_multiple_choice"];

    /// <summary>Input variables of the form, containers with readable fields opened.</summary>
    public static List<CatalogVariable> Inputs(IReadOnlyList<CatalogVariable> form)
    {
        ArgumentNullException.ThrowIfNull(form);
        var result = new List<CatalogVariable>();
        foreach (var v in form)
        {
            if (v.Fields.Count > 0)
            {
                result.AddRange(Inputs(v.Fields));
            }
            else if (v.Input && !string.IsNullOrEmpty(v.Name))
            {
                result.Add(v);
            }
        }

        return result;
    }

    public static VariableCheckResult Run(IReadOnlyList<CatalogVariable> form, IReadOnlyDictionary<string, JsonElement> given)
    {
        ArgumentNullException.ThrowIfNull(form);
        ArgumentNullException.ThrowIfNull(given);
        var reason = NotOrderable(form);
        var inputs = Inputs(form);
        var byName = inputs.ToDictionary(v => v.Name!, StringComparer.Ordinal);
        var problems = new List<string>();
        var values = new Dictionary<string, string>(StringComparer.Ordinal);
        string? requestedFor = null;

        foreach (var v in inputs)
        {
            var name = v.Name!;
            if (!given.TryGetValue(name, out var raw) || raw.ValueKind is JsonValueKind.Null || Text(raw) is "")
            {
                if (v.Mandatory && v.Type is not ("attachment" or "masked"))
                {
                    problems.Add(string.IsNullOrWhiteSpace(v.Label) || v.Label == name ? $"{name} is mandatory." : $"{name} ({v.Label}) is mandatory.");
                }

                continue;
            }

            if (Text(raw) is not { } text)
            {
                problems.Add($"{name}: value must be text, a number or true/false.");
                continue;
            }

            if (Value(v, text, out var problem) is { } value)
            {
                values[name] = value;
                if (IsRequestedFor(v))
                {
                    requestedFor = value;
                }
            }
            else
            {
                problems.Add(problem!);
            }
        }

        problems.AddRange(given.Keys.Where(k => !byName.ContainsKey(k)).Select(k => $"{Short(k)} is not a variable of this item."));
        return new VariableCheckResult(values, problems, reason, requestedFor);
    }

    /// <summary>The <c>requested_for</c> type, or a person reference named <c>requested_for</c>.</summary>
    public static bool IsRequestedFor(CatalogVariable v) =>
        v.Type == "requested_for" || (v.Type == "reference" && v.ReferenceTable == "sys_user" && v.Name == "requested_for");

    private static string? NotOrderable(IReadOnlyList<CatalogVariable> form)
    {
        foreach (var v in Flatten(form))
        {
            if (v.Mandatory && v.Type == "attachment")
            {
                return "it needs an attachment";
            }

            if (v.Mandatory && v.FieldsNotReadable)
            {
                return "its form has fields Snow MCP cannot read";
            }

            if (v.Mandatory && v.Type == "masked")
            {
                return "it needs a masked (password) field";
            }
        }

        return null;
    }

    private static IEnumerable<CatalogVariable> Flatten(IReadOnlyList<CatalogVariable> form) =>
        form.SelectMany(v => v.Fields.Count > 0 ? Flatten(v.Fields).Prepend(v) : [v]);

    private static string? Text(JsonElement e) => e.ValueKind switch
    {
        JsonValueKind.String => e.GetString(),
        JsonValueKind.Number => e.GetRawText(),
        JsonValueKind.True => "true",
        JsonValueKind.False => "false",
        JsonValueKind.Array when e.EnumerateArray().All(x => x.ValueKind == JsonValueKind.String) =>
            string.Join(",", e.EnumerateArray().Select(x => x.GetString())),
        _ => null,
    };

    private static string? Value(CatalogVariable v, string text, out string? problem)
    {
        var (value, failure) = Check(v, text);
        problem = failure;
        return failure is null ? value : null;
    }

    private static (string? Value, string? Problem) Check(CatalogVariable v, string text)
    {
        var name = v.Name!;
        if (text.Length > MaxText)
        {
            return (null, $"{name} is longer than {MaxText} characters.");
        }

        static (string?, string?) Fail(string p) => (null, p);

        switch (v.Type)
        {
            case "attachment":
                return Fail($"{name}: attachments cannot be set here.");
            case "masked":
                return Fail($"{name}: masked (password) fields cannot be set here.");
            case var t when ChoiceTypes.Contains(t) && v.Choices.Count > 0:
                return v.Choices.Any(c => c.Value == text)
                    ? (text, null)
                    : Fail($"{name}: \"{Short(text)}\" is not one of {string.Join(", ", v.Choices.Select(c => c.Value))}.");
            case "yes_no":
                return text switch
                {
                    "true" => ("Yes", null),
                    "false" => ("No", null),
                    _ => Fail($"{name}: \"{Short(text)}\" must be true or false."),
                };
            case "checkbox":
                return text is "true" or "false" ? (text, null) : Fail($"{name}: \"{Short(text)}\" must be true or false.");
            case "numeric_scale":
                return long.TryParse(text, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out _)
                    ? (text, null)
                    : Fail($"{name}: \"{Short(text)}\" must be a whole number.");
            case "date":
                return DateOnly.TryParseExact(text, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)
                    ? (text, null)
                    : Fail($"{name}: \"{Short(text)}\" must be a date like 2027-01-31.");
            case "date_time":
                return DateTime.TryParseExact(text, "yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture, DateTimeStyles.None, out _)
                    ? (text, null)
                    : Fail($"{name}: \"{Short(text)}\" must be a date and time like 2027-01-31 14:00:00.");
            case "reference" or "requested_for":
                return SysIds.IsValid(text) ? (text, null) : Fail($"{name}: \"{Short(text)}\" must be a sys_id.");
            case "list_collector":
                return text.Split(',').All(SysIds.IsValid)
                    ? (text, null)
                    : Fail($"{name}: \"{Short(text)}\" must be sys_ids separated by commas.");
            case "email":
                return EmailPattern().IsMatch(text) ? (text, null) : Fail($"{name}: \"{Short(text)}\" must be one e-mail address.");
            default:
                return (text, null);
        }
    }

    /// <summary>Echo of a value in a message, cut so a long text does not fill the answer.</summary>
    private static string Short(string text) => text.Length <= 60 ? text : text[..57] + "...";

    [GeneratedRegex(@"^[^@\s,;]+@[^@\s,;]+\.[^@\s,;]+$")]
    private static partial Regex EmailPattern();
}
