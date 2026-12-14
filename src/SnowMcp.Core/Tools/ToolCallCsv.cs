using System.Globalization;
using System.Text;

namespace SnowMcp.Core.Tools;

/// <summary>CSV export of tool call records (spec log-page, "Export"; design D7), as AzDO MCP's audit log.</summary>
public static class ToolCallCsv
{
    public const string Header = "Time;Client;Tool;Result;Rule;Duration (s);Item sys_id;Request";

    /// <summary>Writes the records in the given order: semicolons, UTF-8 with BOM, local time.</summary>
    public static void Write(IEnumerable<ToolCallRecord> records, string path, TimeZoneInfo? zone = null)
    {
        File.WriteAllText(path, ToText(records, zone), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    public static string ToText(IEnumerable<ToolCallRecord> records, TimeZoneInfo? zone = null)
    {
        ArgumentNullException.ThrowIfNull(records);
        zone ??= TimeZoneInfo.Local;
        var text = new StringBuilder(Header).Append("\r\n");
        foreach (var r in records)
        {
            var local = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(r.Time, DateTimeKind.Utc), zone);
            string?[] values =
            [
                local.ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture),
                r.Client,
                r.Tool,
                ToolCallRecord.Name(r.Result) + (r.Asked ? " (asked)" : ""),
                r.Rule,
                (r.Ms / 1000.0).ToString("0.0", CultureInfo.InvariantCulture),
                r.SysId,
                r.Request,
            ];
            text.AppendJoin(';', values.Select(Cell)).Append("\r\n");
        }

        return text.ToString();
    }

    /// <summary>Formula prefix <c>'</c> for <c>= + - @</c>; quotes around <c>;</c>, <c>"</c> and line breaks.</summary>
    public static string Cell(string? value)
    {
        var v = value ?? "";
        if (v.Length > 0 && v[0] is '=' or '+' or '-' or '@')
        {
            v = "'" + v;
        }

        return v.AsSpan().IndexOfAny(";\"\r\n") >= 0 ? "\"" + v.Replace("\"", "\"\"", StringComparison.Ordinal) + "\"" : v;
    }
}
