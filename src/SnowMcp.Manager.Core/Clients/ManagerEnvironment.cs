using SnowMcp.Core;

namespace SnowMcp.Manager.Core.Clients;

/// <summary>Folders of the user and of the running Manager (copied in part from AzDO MCP's Services.cs).</summary>
public sealed class ManagerEnvironment
{
    public required string LocalAppData { get; init; }

    public required string AppData { get; init; }

    public required string UserProfile { get; init; }

    /// <summary>Folder of the running Manager (contains snow-mcp.exe).</summary>
    public required string AppDirectory { get; init; }

    public static ManagerEnvironment FromSystem() => new()
    {
        LocalAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
        AppData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData),
        UserProfile = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile),
        AppDirectory = AppContext.BaseDirectory,
    };

    /// <summary>%LOCALAPPDATA%\SnowMcp\current – the Velopack install folder that survives updates.</summary>
    public string InstalledDirectory => Path.Combine(LocalAppData, "SnowMcp", "current");

    public bool IsInstalled =>
        Path.GetFullPath(AppDirectory).TrimEnd('\\', '/').Equals(Path.GetFullPath(InstalledDirectory).TrimEnd('\\', '/'), StringComparison.OrdinalIgnoreCase);

    /// <summary>The path written into client configs: the stable installed path, or the portable folder.</summary>
    public string ServerExePath => IsInstalled
        ? Path.Combine(InstalledDirectory, ProductInfo.ServerExe)
        : Path.Combine(AppDirectory, ProductInfo.ServerExe);

    /// <summary>Path for display, with %LOCALAPPDATA% instead of the user folder.</summary>
    public string ServerExeDisplayPath => ServerExePath.StartsWith(LocalAppData, StringComparison.OrdinalIgnoreCase)
        ? "%LOCALAPPDATA%" + ServerExePath[LocalAppData.Length..]
        : ServerExePath;

    /// <summary>True when <paramref name="folder"/> is the user profile or lies inside it.</summary>
    public bool IsInsideUserProfile(string folder)
    {
        var profile = Path.TrimEndingDirectorySeparator(Path.GetFullPath(UserProfile));
        var full = Path.TrimEndingDirectorySeparator(Path.GetFullPath(folder));
        return full.Equals(profile, StringComparison.OrdinalIgnoreCase)
            || full.StartsWith(profile + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
            || full.StartsWith(profile + Path.AltDirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }
}
