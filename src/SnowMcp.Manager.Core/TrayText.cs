using SnowMcp.Core;

namespace SnowMcp.Manager.Core;

/// <summary>Texts of the tray icon (spec manager-shell).</summary>
public static class TrayText
{
    public static string Tooltip => $"{ProductInfo.ProductName} {ProductInfo.Version}";

    public const string Open = "Open";

    public const string Exit = "Exit";

    public const string WindowTitle = "Snow MCP Manager";
}
