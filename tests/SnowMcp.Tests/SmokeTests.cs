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
        using var p = new ClientTestProfile();
        var vm = new MainViewModel(null!, [MainViewModel.CatalogPage(null!), MainViewModel.ClientsPage(p.Page())], MainViewModel.CatalogKey);
        Assert.Equal("Snow MCP Manager", MainViewModel.Title);
        Assert.Equal(["Catalog & permissions", "MCP clients"], vm.NavItems.Select(n => n.Title));
        Assert.Equal(MainViewModel.CatalogKey, vm.Current.Key);
        Assert.Equal(("Open", "Exit"), (TrayText.Open, TrayText.Exit));
    }

    [Fact]
    public void Selecting_mcp_clients_shows_the_page()
    {
        using var p = new ClientTestProfile();
        var clients = p.Page();
        var vm = new MainViewModel(null!, [MainViewModel.CatalogPage(null!), MainViewModel.ClientsPage(clients)], MainViewModel.CatalogKey);
        Assert.Equal("not set up", clients.Tools[0].Desktop.Status.Text);

        // A client file changed outside the Manager shows up when the page is selected.
        p.Clients.WriteClaudeDesktop();
        vm.Current = vm.NavItems[^1];
        Assert.Same(clients, vm.Page);
        Assert.Same(clients, vm.PageFor(MainViewModel.ClientsKey));
        Assert.Equal("set up", clients.Tools[0].Desktop.Status.Text);
    }
}
