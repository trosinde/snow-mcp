using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace SnowMcp.Core.Tools;

/// <summary>Result of a tool call in the log (spec tool-call-log, "Result values").</summary>
public enum ToolResult
{
    Ok,
    Ordered,
    Denied,
    [JsonStringEnumMemberName("timed out")]
    TimedOut,
    Blocked,
    Refused,
    Error,
}

/// <summary>
/// One tool call in the log (spec tool-call-log, design D1/D2): metadata only, never arguments except a <c>sys_id</c>.
/// Written as one JSON object per line; fields that are not set are left out, except <c>client</c> and <c>error</c>.
/// </summary>
public sealed record ToolCallRecord
{
    /// <summary>End of the call, UTC.</summary>
    public required DateTime Time { get; init; }

    public required string Tool { get; init; }

    /// <summary>MCP client name, or null.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Client { get; init; }

    public ToolResult Result { get; init; }

    /// <summary>The error text the tool returned, or null.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.Never)]
    public string? Error { get; init; }

    public int Results { get; init; }

    public long Ms { get; init; }

    /// <summary>The item or request the call was about.</summary>
    public string? SysId { get; init; }

    /// <summary>The order rule text.</summary>
    public string? Rule { get; init; }

    /// <summary>True when the call went through the approval window.</summary>
    [JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingDefault)]
    public bool Asked { get; init; }

    /// <summary>REQ number of a placed order.</summary>
    public string? Request { get; init; }

    /// <summary><c>sys_id</c> of the request of a placed order.</summary>
    public string? RequestSysId { get; init; }

    /// <summary>Options for the log lines: snake_case, nulls left out, results as their log names.</summary>
    public static JsonSerializerOptions Json { get; } = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Converters = { new JsonStringEnumConverter<ToolResult>(JsonNamingPolicy.SnakeCaseLower, allowIntegerValues: false) },
    };

    /// <summary>The log name of a result (<c>ok</c>, <c>timed out</c>, …).</summary>
    public static string Name(ToolResult result) => JsonSerializer.Serialize(result, Json).Trim('"');

    /// <summary>Day file of a record: <c>calls-yyyyMMdd.jsonl</c> by the UTC date.</summary>
    public static string FileName(DateTime utc) => string.Create(CultureInfo.InvariantCulture, $"calls-{utc:yyyyMMdd}.jsonl");
}

/// <summary>Log of tool calls (spec tool-call-log).</summary>
public interface IToolLog
{
    void Write(ToolCallRecord record);
}

/// <summary>
/// Appends one JSON line per call to <c>calls-yyyyMMdd.jsonl</c> (design D3): one writer at a time, readers and the
/// retention allowed; on a sharing violation it retries, then gives up silently. Logging never fails a call.
/// </summary>
public sealed class FileToolLog(string directory) : IToolLog
{
    public const int Attempts = 20;

    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(25);

    // On Windows, FileShare.Read keeps a second writer out and lets the Manager read. On other systems .NET maps share
    // modes to advisory locks and only FileShare.None takes an exclusive one, so writers there exclude each other too.
    private static readonly FileShare Share = OperatingSystem.IsWindows() ? FileShare.Read | FileShare.Delete : FileShare.None;

    public void Write(ToolCallRecord record)
    {
        ArgumentNullException.ThrowIfNull(record);
        var line = Encoding.UTF8.GetBytes(JsonSerializer.Serialize(record, ToolCallRecord.Json) + "\n");
        var path = Path.Combine(directory, ToolCallRecord.FileName(record.Time));
        for (var attempt = 1; attempt <= Attempts; attempt++)
        {
            try
            {
                Directory.CreateDirectory(directory);
                using var file = new FileStream(path, FileMode.Append, FileAccess.Write, Share);
                file.Write(line);
                return;
            }
            catch (IOException) when (attempt < Attempts)
            {
                Thread.Sleep(Pause);
            }
            catch (IOException)
            {
                // Logging must never break a call.
            }
            catch (UnauthorizedAccessException)
            {
                return;
            }
        }
    }
}
