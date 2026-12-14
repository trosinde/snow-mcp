using System.Globalization;

namespace SnowMcp.Core.Tools;

/// <summary>Metadata log of tool calls (design D11): never arguments except a <c>sys_id</c>.</summary>
public interface IToolLog
{
    void Write(string tool, string? failure, int results, TimeSpan duration, string? sysId, string? client = null);
}

public sealed class FileToolLog(string directory, TimeProvider time) : IToolLog
{
    private readonly Lock _gate = new();

    public void Write(string tool, string? failure, int results, TimeSpan duration, string? sysId, string? client = null)
    {
        var now = time.GetUtcNow();
        var outcome = failure is null ? "ok" : $"error \"{failure.Replace('"', '\'').ReplaceLineEndings(" ")}\"";
        var id = sysId is null ? "" : $" sys_id={sysId}";
        var who = client is null ? "" : $" client=\"{client.Replace('"', '\'').ReplaceLineEndings(" ")}\"";
        var line = string.Create(CultureInfo.InvariantCulture, $"{now:O} {tool} {outcome} results={results}{id}{who} ms={duration.TotalMilliseconds:0}");
        try
        {
            lock (_gate)
            {
                Directory.CreateDirectory(directory);
                File.AppendAllText(Path.Combine(directory, $"server-{now:yyyyMMdd}.log"), line + Environment.NewLine);
            }
        }
        catch (IOException)
        {
            // Logging must never break a call.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
