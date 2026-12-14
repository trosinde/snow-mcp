namespace SnowMcp.Core.Edge;

/// <summary>
/// Removal of the service's Edge profile folder for the forget request (design D5 of add-connection-page): only
/// <c>&lt;data folder&gt;\EdgeProfile</c> is ever deleted, and a link in its place is removed as a link only.
/// </summary>
public static class EdgeProfileGuard
{
    public const string FolderName = "EdgeProfile";

    private const int Tries = 5;
    private static readonly TimeSpan Pause = TimeSpan.FromMilliseconds(200);

    /// <summary>True only for <c>EdgeProfile</c> directly inside <paramref name="dataDirectory"/>.</summary>
    public static bool IsServiceProfile(string folder, string dataDirectory)
    {
        if (string.IsNullOrWhiteSpace(folder) || string.IsNullOrWhiteSpace(dataDirectory))
        {
            return false;
        }

        var full = Normalise(folder);
        var data = Normalise(dataDirectory);
        var comparison = OperatingSystem.IsWindows() ? StringComparison.OrdinalIgnoreCase : StringComparison.Ordinal;
        return string.Equals(Path.GetFileName(full), FolderName, comparison)
            && string.Equals(Path.GetDirectoryName(full), data, comparison)
            && !string.Equals(Path.GetPathRoot(data), data, comparison);
    }

    /// <summary>
    /// Deletes the folder with up to 5 tries 200 ms apart (Edge child processes release files late). A symbolic link
    /// or junction is removed itself, never followed. A missing folder is fine.
    /// </summary>
    /// <exception cref="IOException">The folder could not be deleted after the last try.</exception>
    /// <exception cref="UnauthorizedAccessException">The folder could not be deleted after the last try.</exception>
    public static async Task DeleteAsync(string folder, TimeProvider time)
    {
        for (var attempt = 1; ; attempt++)
        {
            try
            {
                var info = new DirectoryInfo(folder);
                if (info.LinkTarget is not null || (info.Exists && info.Attributes.HasFlag(FileAttributes.ReparsePoint)))
                {
                    info.Delete(recursive: false);
                }
                else if (info.Exists)
                {
                    info.Delete(recursive: true);
                }

                return;
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException && attempt < Tries)
            {
                await Task.Delay(Pause, time).ConfigureAwait(false);
            }
        }
    }

    private static string Normalise(string path) => Path.TrimEndingDirectorySeparator(Path.GetFullPath(path.Trim()));
}
