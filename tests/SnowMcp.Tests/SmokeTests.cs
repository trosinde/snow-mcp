using SnowMcp.Core;
using SnowMcp.Manager.Core;

namespace SnowMcp.Tests;

public class SmokeTests
{
    [Fact]
    public void Names_match_the_planning()
    {
        Assert.Equal("Snow MCP Manager", ProductInfo.ProductName);
        Assert.Equal("servicenow", ProductInfo.ServerName);
        Assert.Equal("snow-mcp.exe", ProductInfo.ServerExe);
        Assert.Equal("SnowMcp.Manager.exe", ProductInfo.ManagerExe);
    }

    [Fact]
    public void Tray_tooltip_names_product_and_version()
    {
        Assert.Equal($"Snow MCP Manager {ProductInfo.Version}", TrayText.Tooltip);
        Assert.DoesNotContain('+', ProductInfo.Version);
    }
}
