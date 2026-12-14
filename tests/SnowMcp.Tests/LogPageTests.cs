using System.Text;
using System.Text.Json.Nodes;
using SnowMcp.Core.Session;
using SnowMcp.Core.Tools;
using SnowMcp.Manager.Core.Platform;
using SnowMcp.Manager.Core.ViewModels;

namespace SnowMcp.Tests;

/// <summary>Spec log-page: the page "Log" on the view model, driven without a timer.</summary>
public sealed class LogPageTests : IDisposable
{
    private const string Request = "aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa";
    private readonly string _dir = Directory.CreateTempSubdirectory("snowmcp-logpage-").FullName;
    private readonly ManualTimeProvider _time = new();
    private readonly FakeDialogs _dialogs = new();
    private SnowSettings _settings = Fixtures.Settings();
    private JsonObject? _catalog;

    private LogPageViewModel Page()
    {
        var page = new LogPageViewModel(new ToolCallLogReader(_dir, _time), () => _settings, () => _catalog, _dialogs, _time, TimeZoneInfo.Utc);
        page.Activate();
        return page;
    }

    private void Log(ToolCallRecord record) => new FileToolLog(_dir).Write(record);

    private static ToolCallRecord Call(string tool, int minute, ToolResult result = ToolResult.Ok) => new()
    {
        Time = new DateTime(2026, 12, 13, 8, minute, 0, DateTimeKind.Utc),
        Tool = tool,
        Client = "Claude Code",
        Result = result,
        Results = 1,
        Ms = 1234,
    };

    private static ToolCallRecord Order(int minute, ToolResult result, bool asked = true) => Call("snow_order_item", minute, result) with
    {
        SysId = Fixtures.Laptop,
        Rule = "Ask, set on the item",
        Asked = asked,
        Request = result == ToolResult.Ordered ? "REQ0010001" : null,
        RequestSysId = result == ToolResult.Ordered ? Request : null,
    };

    [Fact]
    public void Newest_first()
    {
        Log(Call("snow_get_item", 0));
        Log(Call("snow_order_item", 5) with { Client = null });
        var page = Page();
        Assert.Equal(["snow_order_item", "snow_get_item"], page.Rows.Select(r => r.Tool));
        var top = page.Rows[0];
        Assert.Equal(("2026-12-13 08:05:00", "–", "–", "1.2 s"), (top.Time, top.Client, top.Rule, top.Duration));
        Assert.False(page.IsEmpty);
    }

    [Theory]
    [InlineData(ToolResult.Ok, false, null, "OK", StatusLevel.Ok)]
    [InlineData(ToolResult.Ordered, true, "REQ0010001", "ordered REQ0010001 (asked)", StatusLevel.Ok)]
    [InlineData(ToolResult.Ordered, false, "REQ0010001", "ordered REQ0010001", StatusLevel.Ok)]
    [InlineData(ToolResult.Denied, true, null, "denied (asked)", StatusLevel.Warning)]
    [InlineData(ToolResult.TimedOut, true, null, "timed out (asked)", StatusLevel.Warning)]
    [InlineData(ToolResult.Blocked, false, null, "blocked", StatusLevel.Warning)]
    [InlineData(ToolResult.Refused, false, null, "refused", StatusLevel.Warning)]
    [InlineData(ToolResult.Error, false, null, "error", StatusLevel.Error)]
    public void Result_text_and_colour(ToolResult result, bool asked, string? request, string text, StatusLevel level)
    {
        var pill = LogRow.ResultPill(Call("snow_order_item", 0, result) with { Asked = asked, Request = request });
        Assert.Equal((text, level), (pill.Text, pill.Level));
    }

    [Fact]
    public void Empty_text()
    {
        var page = Page();
        Assert.True(page.IsEmpty);
        Assert.Empty(page.Rows);
        Assert.Equal("No tool calls in the last 30 days.", LogPageViewModel.EmptyText);
    }

    [Fact]
    public void Filters_and_placeholder_as_in_the_spec()
    {
        Assert.Equal(["All results", "OK", "Ordered", "Asked", "Denied", "Timed out", "Blocked", "Refused", "Error"], LogPageViewModel.Filters);
        Assert.Equal("Tool, client, REQ or sys_id", LogPageViewModel.SearchPlaceholder);
        Assert.Equal("All results", Page().Filter);
    }

    [Fact]
    public void Search_by_req_number()
    {
        Log(Call("snow_get_item", 0));
        Log(Order(1, ToolResult.Ordered));
        Log(Order(2, ToolResult.Denied));
        var page = Page();
        page.SearchText = "req0010001";
        Assert.Equal("ordered REQ0010001 (asked)", Assert.Single(page.Rows).Result.Text);
        page.SearchText = Fixtures.Laptop.ToUpperInvariant();
        Assert.Equal(2, page.Rows.Count);
        page.SearchText = "claude";
        Assert.Equal(3, page.Rows.Count);
    }

    [Fact]
    public void Asked_filter()
    {
        Log(Call("snow_get_item", 0));
        Log(Order(1, ToolResult.Ordered));
        Log(Order(2, ToolResult.TimedOut));
        Log(Order(3, ToolResult.Ordered, asked: false));
        var page = Page();
        page.Filter = LogPageViewModel.FilterAsked;
        Assert.Equal(["timed out (asked)", "ordered REQ0010001 (asked)"], page.Rows.Select(r => r.Result.Text));
    }

    [Fact]
    public void Filter_and_search_together()
    {
        Log(Call("snow_get_item", 0, ToolResult.Error));
        Log(Call("snow_search_items", 1, ToolResult.Error));
        Log(Call("snow_search_items", 2));
        var page = Page();
        page.Filter = LogPageViewModel.FilterError;
        page.SearchText = "SEARCH";
        var row = Assert.Single(page.Rows);
        Assert.Equal(("snow_search_items", "error"), (row.Tool, row.Result.Text));
    }

    [Fact]
    public void Request_link()
    {
        Log(Order(0, ToolResult.Ordered));
        var page = Page();
        Assert.False(page.HasSelection);
        Assert.Equal("Select a call to see its details.", LogPageViewModel.NoSelectionText);
        page.Selected = page.Rows[0];
        Assert.Equal("REQ0010001", page.RequestText);
        Assert.Equal($"https://snow.example.local/sp?id=ticket&table=sc_request&sys_id={Request}", page.RequestUrl);
        Assert.Equal($"https://snow.example.local/sp?id=sc_cat_item&sys_id={Fixtures.Laptop}", page.ItemUrl);
        page.OpenRequestCommand.Execute(null);
        Assert.Equal([page.RequestUrl!], _dialogs.Opened);
    }

    [Fact]
    public void Get_request_links_the_request()
    {
        Log(Call("snow_get_request", 0) with { SysId = Request });
        var page = Page();
        page.Selected = page.Rows[0];
        Assert.Null(page.ItemText);
        Assert.Equal(Request, page.RequestText);
        Assert.Equal($"https://snow.example.local/sp?id=ticket&table=sc_request&sys_id={Request}", page.RequestUrl);
    }

    [Fact]
    public void Item_name_from_cache()
    {
        Log(Call("snow_get_item", 0) with { SysId = Fixtures.Laptop });
        Log(Call("snow_get_item", 1) with { SysId = "e0000000000000000000000000000002" });
        _catalog = new JsonObject { ["items"] = new JsonObject { [Fixtures.Laptop] = new JsonObject { ["name"] = "Standard Laptop" } } };
        var page = Page();
        page.Selected = page.Rows[1];
        Assert.Equal("Standard Laptop", page.ItemText);
        page.Selected = page.Rows[0];
        Assert.Equal("e0000000000000000000000000000002", page.ItemText);
    }

    [Fact]
    public void No_instance_no_link()
    {
        _settings = SnowSettings.Empty;
        Log(Order(0, ToolResult.Ordered));
        var page = Page();
        page.Selected = page.Rows[0];
        Assert.Equal((Fixtures.Laptop, "REQ0010001"), (page.ItemText, page.RequestText));
        Assert.Null(page.ItemUrl);
        Assert.Null(page.RequestUrl);
        page.OpenItemCommand.Execute(null);
        Assert.Empty(_dialogs.Opened);
    }

    [Fact]
    public void Poll_adds_new_call_and_keeps_selection()
    {
        Log(Call("snow_get_item", 0));
        Log(Call("snow_search_items", 1, ToolResult.Error));
        var page = Page();
        page.Filter = LogPageViewModel.FilterAll;
        page.SearchText = "snow_";
        page.Selected = page.Rows[1];
        page.Poll();
        Assert.Equal(2, page.Rows.Count);

        Log(Call("snow_search_items", 2));
        Log(Call("other", 3));
        page.Poll();
        Assert.Equal(["snow_search_items", "snow_search_items", "snow_get_item"], page.Rows.Select(r => r.Tool));
        Assert.Equal("snow_get_item", page.Selected!.Tool);
        Assert.Same(page.Rows[2], page.Selected);
        Assert.Equal("snow_", page.SearchText);

        // Activate reloads all and keeps the selection.
        page.Activate();
        Assert.Equal(3, page.Rows.Count);
        Assert.Equal("snow_get_item", page.Selected!.Tool);
    }

    [Fact]
    public void Filtered_export()
    {
        Log(Order(0, ToolResult.Denied));
        Log(Order(1, ToolResult.Ordered));
        Log(Order(2, ToolResult.Denied));
        Log(Order(3, ToolResult.Denied));
        var file = Path.Join(_dir, "export.csv");
        _dialogs.SavePath = file;
        var page = Page();
        page.Filter = LogPageViewModel.FilterDenied;
        Assert.Equal(3, page.Rows.Count);
        page.ExportCommand.Execute(null);
        Assert.Equal("snow-mcp-log-20261213.csv", _dialogs.DefaultName);
        var lines = File.ReadAllLines(file, Encoding.UTF8);
        Assert.Equal(4, lines.Length);
        Assert.Equal(ToolCallCsv.Header, lines[0]);
        Assert.StartsWith("2026-12-13 08:00:00;", lines[1], StringComparison.Ordinal); // oldest first
        Assert.StartsWith("2026-12-13 08:03:00;", lines[3], StringComparison.Ordinal);
        Assert.Equal("3 entries exported.", page.Status);
    }

    [Fact]
    public void Export_cancelled()
    {
        Log(Call("snow_get_item", 0));
        var page = Page();
        page.ExportCommand.Execute(null);
        Assert.Null(page.Status);
        Assert.Empty(Directory.GetFiles(_dir, "*.csv"));
    }

    [Fact]
    public void Privacy_note_text() =>
        Assert.Equal(
            "Cookies, tokens, search terms, form values and people are never logged. Retention: 30 days, local.",
            LogPageViewModel.PrivacyNote);

    public void Dispose() => Directory.Delete(_dir, true);

    private sealed class FakeDialogs : IDialogs
    {
        public string? SavePath { get; set; }

        public string? DefaultName { get; private set; }

        public List<string> Opened { get; } = [];

        public bool Confirm(string title, string message) => true;

        public void Info(string title, string message)
        {
        }

        public void ShowError(string title, string message) => throw new InvalidOperationException(message);

        public string? SaveFile(string title, string defaultName, string filter)
        {
            DefaultName = defaultName;
            return SavePath;
        }

        public string? PickFolder(string title) => null;

        public void OpenUrl(string url) => Opened.Add(url);

        public void OpenFolder(string path)
        {
        }

        public void CopyText(string text)
        {
        }
    }
}

public class MainViewModelTests
{
    [Fact]
    public void Log_after_catalog_and_page_switches()
    {
        var log = new LogPageViewModel(new ToolCallLogReader(Path.Join(Path.GetTempPath(), "snowmcp-none-" + Guid.NewGuid().ToString("N")), TimeProvider.System), () => SnowSettings.Empty, () => null, null!);
        var vm = new MainViewModel(null!, [MainViewModel.CatalogPage(null!), MainViewModel.LogPage(log)], MainViewModel.CatalogKey);
        Assert.Equal(["Catalog & permissions", "Log"], vm.NavItems.Select(n => n.Title));
        Assert.Equal(MainViewModel.CatalogKey, vm.Current.Key);
        vm.SetWindowVisible(true);
        Assert.False(log.IsActive);
        vm.Current = vm.NavItems[1];
        Assert.Same(log, vm.Page);
        Assert.Same(log, vm.PageFor(MainViewModel.LogKey));
        Assert.True(log.IsActive);

        // Hidden window or another page: the log is not read.
        vm.SetWindowVisible(false);
        Assert.False(log.IsActive);
        vm.SetWindowVisible(true);
        Assert.True(log.IsActive);
        vm.Current = vm.NavItems[0];
        Assert.False(log.IsActive);
    }

    [Fact]
    public void Full_navigation_order_with_connection()
    {
        var log = new LogPageViewModel(new ToolCallLogReader(Path.Join(Path.GetTempPath(), "snowmcp-none-" + Guid.NewGuid().ToString("N")), TimeProvider.System), () => SnowSettings.Empty, () => null, null!);
        var vm = new MainViewModel(null!, [new PageEntry(new NavItem("connection", "Connection", "plug"), new object()), MainViewModel.CatalogPage(null!), MainViewModel.LogPage(log)], MainViewModel.CatalogKey);
        Assert.Equal(["Connection", "Catalog & permissions", "Log"], vm.NavItems.Select(n => n.Title));
        Assert.Equal(MainViewModel.CatalogKey, vm.Current.Key);
    }
}
