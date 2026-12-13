namespace SnowMcp.Core;

/// <summary>Names shared by the server and the Manager (docs/planning.md, "Names").</summary>
public static class ProductInfo
{
    public const string ProductName = "Snow MCP Manager";

    public const string ServerName = "servicenow";

    public const string ServerExe = "snow-mcp.exe";

    public const string ManagerExe = "SnowMcp.Manager.exe";

    /// <summary>Informational version of the running assembly, without the source revision.</summary>
    public static string Version { get; } = ReadVersion();

    private static string ReadVersion()
    {
        var info = typeof(ProductInfo).Assembly
            .GetCustomAttributes(typeof(System.Reflection.AssemblyInformationalVersionAttribute), false)
            .OfType<System.Reflection.AssemblyInformationalVersionAttribute>()
            .FirstOrDefault()?.InformationalVersion ?? "0.0.0";
        var plus = info.IndexOf('+', StringComparison.Ordinal);
        return plus < 0 ? info : info[..plus];
    }
}
