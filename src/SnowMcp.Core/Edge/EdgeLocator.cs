using Microsoft.Win32;

namespace SnowMcp.Core.Edge;

/// <summary>Finds the installed <c>msedge.exe</c> (design D6): App Paths in HKCU, then HKLM, then the usual folders.</summary>
public sealed class EdgeLocator(Func<string, string?> appPath, Func<string, bool> fileExists, Func<string, string?> folder)
{
    public static EdgeLocator System { get; } = new(ReadAppPath, File.Exists, Environment.GetEnvironmentVariable);

    public string? Find()
    {
        foreach (var hive in new[] { "HKEY_CURRENT_USER", "HKEY_LOCAL_MACHINE" })
        {
            var path = appPath(hive);
            if (!string.IsNullOrWhiteSpace(path) && fileExists(path.Trim('"')))
            {
                return path.Trim('"');
            }
        }

        foreach (var variable in new[] { "ProgramFiles(x86)", "ProgramFiles", "LOCALAPPDATA" })
        {
            var root = folder(variable);
            if (string.IsNullOrEmpty(root))
            {
                continue;
            }

            var path = Path.Combine(root, "Microsoft", "Edge", "Application", "msedge.exe");
            if (fileExists(path))
            {
                return path;
            }
        }

        return null;
    }

    private static string? ReadAppPath(string hive) =>
        OperatingSystem.IsWindows()
            ? Registry.GetValue($@"{hive}\SOFTWARE\Microsoft\Windows\CurrentVersion\App Paths\msedge.exe", null, null) as string
            : null;
}
