namespace SnowMcp.Core;

/// <summary>
/// Folders of Snow MCP (docs/planning.md, "Frame taken over"). <c>SNOWMCP_DATA</c> and <c>SNOWMCP_SETTINGS</c>
/// override them for tests and manual runs, so the real profile stays untouched.
/// </summary>
public sealed record AppPaths(string DataDirectory, string SettingsFile, string InstanceSuffix)
{
    public string EdgeProfileDirectory => Path.Combine(DataDirectory, "EdgeProfile");

    public string LogDirectory => Path.Combine(DataDirectory, "logs");

    public static AppPaths FromEnvironment()
    {
        var data = Environment.GetEnvironmentVariable("SNOWMCP_DATA");
        if (string.IsNullOrWhiteSpace(data))
        {
            data = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SnowMcpData");
        }

        var settings = Environment.GetEnvironmentVariable("SNOWMCP_SETTINGS");
        if (string.IsNullOrWhiteSpace(settings))
        {
            settings = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "SnowMcp", "settings.json");
        }

        // Separates pipe and mutex of parallel test runs; empty in production.
        var suffix = Environment.GetEnvironmentVariable("SNOWMCP_INSTANCE") ?? "";
        return new AppPaths(Path.GetFullPath(data), Path.GetFullPath(settings), suffix);
    }
}
