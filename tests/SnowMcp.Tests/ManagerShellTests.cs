using SnowMcp.Core.Session;
using SnowMcp.Core.Tools;
using SnowMcp.Manager.Core.ViewModels;

namespace SnowMcp.Tests;

/// <summary>Spec manager-shell "Main window" with the Connection page.</summary>
public sealed class ManagerShellTests : IDisposable
{
    private readonly ConnectionFixture _f = new();
    private readonly ClientTestProfile _clients = new();

    public void Dispose()
    {
        _f.Dispose();
        _clients.Dispose();
    }

    private MainViewModel Main(out ConnectionPageViewModel connection)
    {
        var catalog = _f.Catalog();
        connection = _f.Page(catalog);
        var log = new LogPageViewModel(new ToolCallLogReader(Path.Join(_f.Root, "logs"), _f.Time), () => SnowSettings.Empty, () => null, _f.Dialogs, _f.Time);
        return new MainViewModel(catalog,
            [ConnectionPageViewModel.Entry(connection), MainViewModel.CatalogPage(catalog), MainViewModel.LogPage(log), MainViewModel.ClientsPage(_clients.Page())],
            ConnectionPageViewModel.StartKey(SnowSettings.Load(_f.SettingsFile)));
    }

    [Fact]
    public void Connection_first_and_start_page()
    {
        var main = Main(out var connection);
        Assert.Equal(["Connection", "Catalog & permissions", "Log", "MCP clients"], main.NavItems.Select(n => n.Title));
        Assert.Equal(ConnectionPageViewModel.Key, main.Current.Key);
        Assert.Same(connection, main.Page);

        _f.WriteSettings("""{ "instanceUrl": "https://snow.example.local" }""");
        main = Main(out _);
        Assert.Equal(MainViewModel.CatalogKey, main.Current.Key);
    }

    [Fact]
    public void Unsaved_rules_keep_the_catalog_page()
    {
        _f.WriteSettings("""{ "instanceUrl": "https://snow.example.local" }""");
        var main = Main(out var connection);
        main.SetWindowVisible(true);
        var stay = true;
        var asked = 0;
        main.CanLeaveCatalog = () =>
        {
            asked++;
            return !stay;
        };
        var changed = new List<string?>();
        main.PropertyChanged += (_, e) => changed.Add(e.PropertyName);

        main.Current = main.NavItems[0];
        Assert.Equal(MainViewModel.CatalogKey, main.Current.Key);
        Assert.Contains(nameof(MainViewModel.Current), changed);
        Assert.Equal(0, _f.Session.StatusCalls);

        stay = false;
        main.Current = main.NavItems[0];
        Assert.Same(connection, main.Page);
        Assert.Equal(2, asked);
        Assert.Equal(1, _f.Session.StatusCalls); // the page became active

        // Hidden window: polling stops; leaving the Connection page needs no question.
        main.SetWindowVisible(false);
        _f.Time.Advance(TimeSpan.FromSeconds(30));
        Assert.Equal(1, _f.Session.StatusCalls);
        main.Current = main.NavItems[1];
        Assert.Equal(2, asked);
    }
}
