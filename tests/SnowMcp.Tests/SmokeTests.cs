using SnowMcp.Core;
using SnowMcp.Core.Session;
using SnowMcp.Core.Tools;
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
    public void Product_version_has_no_build_metadata() => Assert.DoesNotContain('+', ProductInfo.Version);

    /// <summary>All four pages in the order of App.xaml.cs.</summary>
    private static MainViewModel Window(ConnectionFixture f, ClientsViewModel clients, string startKey)
    {
        var catalog = f.Catalog();
        var log = new LogPageViewModel(new ToolCallLogReader(Path.Join(f.Root, "logs"), f.Time), () => SnowSettings.Empty, () => null, f.Dialogs, f.Time);
        return new MainViewModel(catalog,
            [ConnectionPageViewModel.Entry(f.Page(catalog)), MainViewModel.CatalogPage(catalog), MainViewModel.LogPage(log), MainViewModel.ClientsPage(clients)],
            startKey);
    }

    [Fact]
    public void Main_window_title_navigation_and_tray_menu()
    {
        using var f = new ConnectionFixture();
        using var p = new ClientTestProfile();
        var vm = Window(f, p.Page(), MainViewModel.CatalogKey);
        Assert.Equal("Snow MCP Manager", MainViewModel.Title);
        Assert.Equal(["Connection", "Catalog & permissions", "Log", "MCP clients"], vm.NavItems.Select(n => n.Title));
        Assert.Equal(MainViewModel.CatalogKey, vm.Current.Key);
        Assert.Equal(("Open manager", "Sign in again", "Start with Windows", "Exit"),
            (TrayText.OpenManager, TrayText.SignInAgain, TrayText.StartWithWindows, TrayText.Exit));
    }

    [Fact]
    public void Selecting_mcp_clients_shows_the_page()
    {
        using var f = new ConnectionFixture();
        using var p = new ClientTestProfile();
        var clients = p.Page();
        var vm = Window(f, clients, MainViewModel.CatalogKey);
        vm.SetWindowVisible(true);
        Assert.Equal("MCP clients", vm.NavItems[^1].Title);
        Assert.Equal("not set up", clients.Tools[0].Desktop.Status.Text);

        // A client file changed outside the Manager shows up when the page is selected.
        p.Clients.WriteClaudeDesktop();
        vm.Current = vm.NavItems[^1];
        Assert.Same(clients, vm.Page);
        Assert.Same(clients, vm.PageFor(MainViewModel.ClientsKey));
        Assert.Equal("set up", clients.Tools[0].Desktop.Status.Text);
    }
}
