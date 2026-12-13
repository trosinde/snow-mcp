using SnowMcp.Core;

namespace SnowMcp.Manager.Core;

/// <summary>Texts of the tray icon placeholder; the real view models come with the first feature change.</summary>
public static class TrayText
{
    public static string Tooltip => $"{ProductInfo.ProductName} {ProductInfo.Version}";

    public const string Exit = "Exit";
}
