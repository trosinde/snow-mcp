using System.Text;
using System.Text.Json;

namespace SnowMcp.Core.Tools;

/// <summary>
/// Reads the tool call records of the last 30 days (design D4). Remembers per day file the offset after the last
/// complete line, so <see cref="ReadNew"/> returns only records appended since the last call; a line still being
/// written is read next time, a line that is not a record is skipped.
/// </summary>
public sealed class ToolCallLogReader(string directory, TimeProvider time)
{
    public const int Days = 30;

    private readonly Dictionary<string, long> _offsets = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Forgets the offsets and reads all records of the last 30 days, oldest first.</summary>
    public IReadOnlyList<ToolCallRecord> ReadAll()
    {
        _offsets.Clear();
        return ReadNew();
    }

    /// <summary>Records appended since the last read, oldest first.</summary>
    public IReadOnlyList<ToolCallRecord> ReadNew()
    {
        var records = new List<ToolCallRecord>();
        if (!Directory.Exists(directory))
        {
            return records;
        }

        var oldest = time.GetUtcNow().UtcDateTime.AddDays(-Days);
        var firstDay = ToolCallRecord.FileName(oldest.Date);
        string[] files;
        try
        {
            files = Directory.GetFiles(directory, "calls-*.jsonl");
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return records;
        }

        foreach (var file in files.Where(f => string.CompareOrdinal(Path.GetFileName(f), firstDay) >= 0).Order(StringComparer.Ordinal))
        {
            ReadFile(file, records);
        }

        return records.Where(r => r.Time >= oldest).ToList();
    }

    private void ReadFile(string path, List<ToolCallRecord> records)
    {
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            var offset = _offsets.GetValueOrDefault(path);
            if (file.Length < offset)
            {
                offset = 0; // replaced or cut: read again from the start
            }

            file.Seek(offset, SeekOrigin.Begin);
            var bytes = new byte[file.Length - offset];
            file.ReadExactly(bytes);
            var end = Array.LastIndexOf(bytes, (byte)'\n');
            if (end < 0)
            {
                _offsets[path] = offset;
                return;
            }

            foreach (var line in Encoding.UTF8.GetString(bytes, 0, end).Split('\n'))
            {
                if (Parse(line) is { } record)
                {
                    records.Add(record);
                }
            }

            _offsets[path] = offset + end + 1;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // In use or gone: read next time.
        }
    }

    /// <summary>One log line as a record, or null when it is not one.</summary>
    public static ToolCallRecord? Parse(string line)
    {
        ArgumentNullException.ThrowIfNull(line);
        var text = line.Trim();
        if (text.Length == 0)
        {
            return null;
        }

        try
        {
            var record = JsonSerializer.Deserialize<ToolCallRecord>(text, ToolCallRecord.Json);
            return record is null ? null : record with { Time = DateTime.SpecifyKind(record.Time.ToUniversalTime(), DateTimeKind.Utc) };
        }
        catch (JsonException)
        {
            return null;
        }
    }
}
