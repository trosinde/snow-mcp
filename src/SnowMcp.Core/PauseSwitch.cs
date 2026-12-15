namespace SnowMcp.Core;

/// <summary>
/// "Stop all server instances" (spec manager-shell, "Stop and resume"): a marker file in the data folder. Every server
/// checks it at each tool call, so a stop reaches all running instances without a connection to the Manager.
/// </summary>
public sealed class PauseSwitch(string dataDirectory)
{
    public const string FileName = "paused";

    public const string PausedText = "Paused by the user.";

    public string FilePath => Path.Combine(dataDirectory, FileName);

    public static PauseSwitch For(AppPaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        return new PauseSwitch(paths.DataDirectory);
    }

    public bool IsPaused => File.Exists(FilePath);

    public void Set(bool paused)
    {
        if (paused)
        {
            Directory.CreateDirectory(dataDirectory);
            File.WriteAllText(FilePath, "");
        }
        else if (File.Exists(FilePath))
        {
            File.Delete(FilePath);
        }
    }
}
