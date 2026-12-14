using SnowMcp.Core;
using SnowMcp.Manager.Core;
using SnowMcp.Manager.Core.ViewModels;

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

    [Fact]
    public void Main_window_title_navigation_and_tray_menu()
    {
        var vm = new MainViewModel(null!);
        Assert.Equal("Snow MCP Manager", MainViewModel.Title);
        Assert.Equal("Catalog & permissions", Assert.Single(vm.NavItems).Title);
        Assert.Equal(("Open", "Exit"), (TrayText.Open, TrayText.Exit));
    }
}
