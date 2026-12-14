using System.Globalization;
using SnowMcp.Core.Tools;
using SnowMcp.Manager.Core.Platform;

namespace SnowMcp.Manager.Core.ViewModels;

/// <summary>One tool call on the page "Log" (spec log-page, "Call list" and "Result column").</summary>
public sealed class LogRow(ToolCallRecord record, TimeZoneInfo zone)
{
    public const string Missing = "–";

    public ToolCallRecord Record { get; } = record ?? throw new ArgumentNullException(nameof(record));

    /// <summary>Local time, <c>yyyy-MM-dd HH:mm:ss</c>.</summary>
    public string Time { get; } = TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(record.Time, DateTimeKind.Utc), zone)
        .ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture);

    public string Client => Record.Client ?? Missing;

    public string Tool => Record.Tool;

    public string Rule => Record.Rule ?? Missing;

    public string Duration => (Record.Ms / 1000.0).ToString("0.0", CultureInfo.InvariantCulture) + " s";

    public string Results => Record.Results.ToString(CultureInfo.InvariantCulture);

    public string? Error => Record.Error;

    public Pill Result { get; } = ResultPill(record);

    public static Pill ResultPill(ToolCallRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        var text = record.Result switch
        {
            ToolResult.Ok => "OK",
            ToolResult.Ordered => record.Request is { } number ? $"ordered {number}" : "ordered",
            _ => ToolCallRecord.Name(record.Result),
        };
        var level = record.Result switch
        {
            ToolResult.Ok or ToolResult.Ordered => StatusLevel.Ok,
            ToolResult.Error => StatusLevel.Error,
            _ => StatusLevel.Warning,
        };
        return new Pill(record.Asked ? text + " (asked)" : text, level);
    }
}
