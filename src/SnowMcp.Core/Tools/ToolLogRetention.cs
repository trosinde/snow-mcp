using System.Globalization;
using System.Text.RegularExpressions;

namespace SnowMcp.Core.Tools;

/// <summary>
/// Deletes dated log files older than 30 days (spec tool-call-log, "Retention"; design D8): <c>calls-</c>,
/// <c>server-</c> and <c>service-</c> followed by <c>yyyyMMdd</c>. Other files and files in use are kept.
/// </summary>
public static partial class ToolLogRetention
{
    public const int Days = 30;

    /// <summary>Runs the retention; returns the number of deleted files. Never throws for a file or folder.</summary>
    public static int Run(string directory, DateOnly today)
    {
        var limit = today.AddDays(-Days);
        string[] files;
        try
        {
            if (!Directory.Exists(directory))
            {
                return 0;
            }

            files = Directory.GetFiles(directory);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return 0;
        }

        var deleted = 0;
        foreach (var file in files)
        {
            var match = Dated().Match(Path.GetFileName(file));
            if (!match.Success
                || !DateOnly.TryParseExact(match.Groups[1].Value, "yyyyMMdd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var day)
                || day >= limit)
            {
                continue;
            }

            try
            {
                File.Delete(file);
                deleted++;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                // In use: next time.
            }
        }

        return deleted;
    }

    /// <summary>Runs the retention for today's local date.</summary>
    public static int Run(string directory) => Run(directory, DateOnly.FromDateTime(DateTime.Now));

    [GeneratedRegex(@"^(?:calls|server|service)-(\d{8})\.", RegexOptions.CultureInvariant, 1000)]
    private static partial Regex Dated();
}
