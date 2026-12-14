using System.Globalization;
using SnowMcp.Core.Catalog;
using SnowMcp.Core.Permissions;
using SnowMcp.Core.Session;
using SnowMcp.Manager.Core.Mvvm;
using SnowMcp.Manager.Core.Platform;
using SnowMcp.Manager.Core.Settings;
using SnowMcp.Manager.Core.ViewModels;

namespace SnowMcp.Tests;

/// <summary>Spec connection-page, one test per scenario; fakes for the session service.</summary>
public sealed class ConnectionPageTests : IDisposable
{
    private const string Me = """{"result":{"user_name":"max.muster","user_display_name":"Max Muster"}}""";

    private readonly ConnectionFixture _f = new();

    public void Dispose() => _f.Dispose();

    private string Now => _f.Time.GetLocalNow().ToString("HH:mm", CultureInfo.InvariantCulture);

    [Fact]
    public void Page_opens()
    {
        Assert.Equal("Connection", ConnectionPageViewModel.PageTitle);
        Assert.Equal("Enter the instance once. Sign-in runs on its own through your Edge profile; no password, no API key.", ConnectionPageViewModel.Intro);
        Assert.Equal("Connection", ConnectionPageViewModel.Entry(_f.Page()).Item.Title);
    }

    [Fact]
    public void Stored_settings()
    {
        _f.WriteSettings("""{ "instanceUrl": "https://snow.example.local" }""");
        var page = _f.Page();
        Assert.Equal("https://snow.example.local", page.InstanceUrl);
        Assert.Equal("sp", page.PortalPath);
        Assert.False(page.ShowUrlHint);
    }

    [Fact]
    public void Without_settings_the_hint_is_shown()
    {
        var page = _f.Page();
        Assert.Equal("", page.InstanceUrl);
        Assert.True(page.ShowUrlHint);
        Assert.Equal("https://<instance>.service-now.com", ConnectionPageViewModel.UrlHint);
        Assert.Equal("sp", page.PortalPath);
        Assert.False(page.TestCommand.CanExecute(null));
        Assert.False(page.RefreshCommand.CanExecute(null));
    }

    [Theory]
    [InlineData("https://snow.example.local/sp", "sp", "Enter the URL as https://<host>, without a path.")]
    [InlineData("http://snow.example.local", "sp", "Enter the URL as https://<host>, without a path.")]
    [InlineData("https://snow.example.local", "sp/x", "Portal path: 1 to 40 letters, digits, - or _.")]
    public async Task Invalid_input_changes_nothing(string url, string portal, string message)
    {
        _f.WriteSettings("""{ "instanceUrl": "https://old.example.local" }""");
        var page = _f.Page();
        page.InstanceUrl = url;
        page.PortalPath = portal;

        await page.ConnectCommand.ExecuteAsync();

        Assert.Equal(message, page.InstanceMessage);
        Assert.Equal("""{ "instanceUrl": "https://old.example.local" }""", File.ReadAllText(_f.SettingsFile));
        Assert.Empty(_f.Api.Calls);
    }

    [Fact]
    public async Task Other_keys_kept()
    {
        _f.WriteSettings("""
            {
              // test switches
              "testing": { "approvalSeconds": 5 }
            }
            """);
        var page = _f.Page();
        page.InstanceUrl = " https://snow.example.local/ ";

        await page.ConnectCommand.ExecuteAsync();

        var text = File.ReadAllText(_f.SettingsFile);
        Assert.Contains("// test switches", text, StringComparison.Ordinal);
        Assert.Contains("\"testing\": { \"approvalSeconds\": 5 }", text, StringComparison.Ordinal);
        Assert.Contains("\"instanceUrl\": \"https://snow.example.local\"", text, StringComparison.Ordinal);
        Assert.Contains("\"portalPath\": \"sp\"", text, StringComparison.Ordinal);
        Assert.Equal("https://snow.example.local", page.InstanceUrl);
    }

    [Fact]
    public async Task Broken_file()
    {
        _f.WriteSettings("{ broken");
        var page = _f.Page();
        page.InstanceUrl = "https://snow.example.local";

        await page.ConnectCommand.ExecuteAsync();

        Assert.StartsWith("Settings not saved: ", page.InstanceMessage, StringComparison.Ordinal);
        Assert.Equal("{ broken", File.ReadAllText(_f.SettingsFile));
        Assert.Empty(_f.Api.Calls);
    }

    [Fact]
    public async Task First_connect()
    {
        _f.Api.On(SessionPaths.CurrentUser, Me);
        var page = _f.Page();
        page.InstanceUrl = "https://snow.example.local";
        Assert.True(page.ConnectCommand.CanExecute(null));

        await page.ConnectCommand.ExecuteAsync();

        Assert.Equal("Connected to snow.example.local.", page.InstanceMessage);
        Assert.Equal($"{Now} · Connected to snow.example.local.", page.LastResult);
        Assert.Equal((2, 4, 0), (page.Catalog.CatalogCount, page.Catalog.CategoryCount, page.Catalog.ItemCount));
        Assert.Equal(SessionPaths.CurrentUser, _f.Api.Calls[0]);
        Assert.Contains("/api/sn_sc/servicecatalog/catalogs", _f.Api.Calls);
        Assert.DoesNotContain(_f.Api.Calls, c => c.StartsWith("/api/sn_sc/servicecatalog/items", StringComparison.Ordinal));
        Assert.True(page.TestCommand.CanExecute(null));
    }

    [Fact]
    public async Task Sign_in_fails()
    {
        _f.Api.On(SessionPaths.CurrentUser, """{"error":{"message":"User Not Authenticated"}}""", 401);
        var page = _f.Page();
        page.InstanceUrl = "https://snow.example.local";

        await page.ConnectCommand.ExecuteAsync();

        Assert.Equal(new Uri("https://snow.example.local/"), SnowSettings.Load(_f.SettingsFile).Instance);
        Assert.Equal("ServiceNow answered 401 for the current user.", page.InstanceMessage);
        Assert.Equal([SessionPaths.CurrentUser], _f.Api.Calls);
    }

    [Fact]
    public async Task Other_instance()
    {
        _f.WriteSettings("""{ "instanceUrl": "https://snow.example.local" }""");
        _f.Cache.Store(CacheBatch.Of(
            catalogs: [new CatalogInfo("c0000000000000000000000000000009", "Old catalog", null)],
            items: [new ItemSummary("e0000000000000000000000000000009", "Old item", null, [], [], null)]));
        var rules = new PermissionSettings();
        rules.Set(Level.Item, "e0000000000000000000000000000009", new LevelRule(Access.Blocked, null));
        _f.Store.Save(rules);
        var permissions = File.ReadAllText(_f.Store.File);
        _f.Api.On(SessionPaths.CurrentUser, Me);
        var page = _f.Page();
        page.InstanceUrl = "https://other.example.local";

        await page.ConnectCommand.ExecuteAsync();

        var cache = _f.Cache.Load();
        Assert.False(((System.Text.Json.Nodes.JsonObject)cache["catalogs"]!).ContainsKey("c0000000000000000000000000000009"));
        Assert.Empty((System.Text.Json.Nodes.JsonObject)cache["items"]!);
        Assert.Equal(2, page.Catalog.CatalogCount);
        Assert.Equal(permissions, File.ReadAllText(_f.Store.File));
        Assert.Equal("Connected to other.example.local.", page.InstanceMessage);
    }

    [Fact]
    public async Task Same_instance_keeps_the_cache()
    {
        _f.WriteSettings("""{ "instanceUrl": "https://snow.example.local" }""");
        _f.Cache.Store(CacheBatch.Of(items: [new ItemSummary("e0000000000000000000000000000009", "Item", null, [], [], null)]));
        _f.Api.On(SessionPaths.CurrentUser, Me);
        var page = _f.Page();
        page.PortalPath = "esc";

        await page.ConnectCommand.ExecuteAsync();

        Assert.Equal(1, page.Catalog.ItemCount);
        Assert.Equal("esc", SnowSettings.Load(_f.SettingsFile).PortalPath);
    }

    public static TheoryData<string?, bool, string, string, string> States => new()
    {
        { "Idle", true, "Edge closed", "Closed · starts on the next call", "Running for snow.example.local · 2 connections" },
        { "Running", true, "Signed in", "Running hidden · closes after 10 min without calls", "Running for snow.example.local · 2 connections" },
        { "SigningIn", true, "Waiting for confirmation", "Window shown for the sign-in confirmation", "Running for snow.example.local · 2 connections" },
        { "Unavailable", true, "Edge not found", "Microsoft Edge not found", "Running for snow.example.local · 2 connections" },
        { null, true, "Not running", "–", "Not running · starts with the first call" },
        { null, false, "Not configured", "–", "Not running · starts with the first call" },
    };

    [Theory]
    [MemberData(nameof(States))]
    public void Pill_and_rows_per_state(string? state, bool hasInstance, string pill, string edge, string service)
    {
        var view = SignInView.From(state is null ? null : new SessionStatus(state, 2, "snow.example.local"), hasInstance);
        Assert.Equal((pill, edge, service), (view.Pill.Text, view.Edge, view.Service));
    }

    [Fact]
    public void Rows_from_the_status_on_the_page()
    {
        _f.WriteSettings("""{ "instanceUrl": "https://snow.example.local" }""");
        _f.Session.Status = new SessionStatus("Running", 2, "snow.example.local");
        var page = _f.Page();
        page.Activate();
        Assert.Equal("Signed in", page.Pill.Text);
        Assert.Equal("Running hidden · closes after 10 min without calls", page.EdgeText);
        Assert.Equal("Running for snow.example.local · 2 connections", page.ServiceText);
        Assert.Equal("Hidden Edge window, company sign-in, no click needed", ConnectionPageViewModel.HowText);
        Assert.Equal("In the Edge profile of Snow MCP · cookies never leave Edge", ConnectionPageViewModel.SessionStoredText);
        Assert.Equal("Not tested yet", page.User);
        page.Deactivate();
    }

    [Fact]
    public void Confirmation_window_appears()
    {
        _f.WriteSettings("""{ "instanceUrl": "https://snow.example.local" }""");
        _f.Session.Status = new SessionStatus("Idle", 1, "snow.example.local");
        var page = _f.Page();
        page.Activate();
        Assert.Equal("Edge closed", page.Pill.Text);

        _f.Session.Status = new SessionStatus("SigningIn", 1, "snow.example.local");
        _f.Time.Advance(TimeSpan.FromSeconds(5));

        Assert.Equal("Waiting for confirmation", page.Pill.Text);
        page.Deactivate();
    }

    [Fact]
    public void Status_is_polled_only_while_active()
    {
        var page = _f.Page();
        _f.Time.Advance(TimeSpan.FromSeconds(30));
        Assert.Equal(0, _f.Session.StatusCalls);

        page.Activate();
        Assert.Equal(1, _f.Session.StatusCalls);
        _f.Time.Advance(TimeSpan.FromSeconds(5));
        _f.Time.Advance(TimeSpan.FromSeconds(5));
        Assert.Equal(3, _f.Session.StatusCalls);

        page.Deactivate();
        _f.Time.Advance(TimeSpan.FromSeconds(30));
        Assert.Equal(3, _f.Session.StatusCalls);

        page.Activate();
        Assert.Equal(4, _f.Session.StatusCalls);
        page.Deactivate();
    }

    [Fact]
    public async Task Polls_do_not_overlap()
    {
        var gate = new TaskCompletionSource<SessionStatus?>(TaskCreationOptions.RunContinuationsAsynchronously);
        _f.Session.Gate = gate.Task;
        var page = _f.Page();
        page.Activate();
        await page.PollAsync();
        _f.Time.Advance(TimeSpan.FromSeconds(20));
        Assert.Equal(1, _f.Session.StatusCalls);
        page.Deactivate();
        gate.SetResult(null);
    }

    [Fact]
    public async Task Test_succeeds()
    {
        _f.WriteSettings("""{ "instanceUrl": "https://snow.example.local" }""");
        _f.Api.On(SessionPaths.CurrentUser, Me);
        var page = _f.Page();

        await page.TestCommand.ExecuteAsync();

        Assert.Equal($"{Now} · Connected to snow.example.local.", page.LastResult);
        Assert.Equal("Max Muster · from the Edge session", page.User);
        Assert.Equal(1, _f.Session.StatusCalls); // status after the action
    }

    [Fact]
    public async Task Name_not_readable()
    {
        _f.WriteSettings("""{ "instanceUrl": "https://snow.example.local" }""");
        _f.Api.On(SessionPaths.CurrentUser, """{"result":{"user_name":"max.muster"}}""");
        var page = _f.Page();

        await page.TestCommand.ExecuteAsync();

        Assert.Equal("Name not readable", page.User);
    }

    [Fact]
    public async Task Test_fails()
    {
        _f.WriteSettings("""{ "instanceUrl": "https://snow.example.local" }""");
        _f.Api.Failure = new SessionException(SessionErrors.EdgeNotFound);
        var page = _f.Page();

        await page.TestCommand.ExecuteAsync();

        Assert.Equal($"{Now} · Microsoft Edge not found", page.LastResult);
        Assert.Equal("Not tested yet", page.User);
    }

    [Fact]
    public async Task Fresh_sign_in()
    {
        _f.WriteSettings("""{ "instanceUrl": "https://snow.example.local" }""");
        _f.Api.On(SessionPaths.CurrentUser, Me);
        var page = _f.Page();

        await page.SignInAgainCommand.ExecuteAsync();

        Assert.Equal([SessionOps.StopEdge], _f.Session.Ops);
        Assert.Equal([SessionPaths.CurrentUser], _f.Api.Calls);
        Assert.Equal($"{Now} · Connected to snow.example.local.", page.LastResult);
    }

    [Fact]
    public async Task Busy_disables_the_session_buttons()
    {
        _f.WriteSettings("""{ "instanceUrl": "https://snow.example.local" }""");
        var stop = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        _f.Session.StopGate = stop.Task;
        var page = _f.Page();

        var running = page.SignInAgainCommand.ExecuteAsync();

        Assert.True(page.Busy);
        Assert.False(page.ConnectCommand.CanExecute(null));
        Assert.False(page.TestCommand.CanExecute(null));
        Assert.False(page.SignInAgainCommand.CanExecute(null));
        Assert.False(page.SignOutCommand.CanExecute(null));
        stop.SetResult();
        await running;
        Assert.True(page.TestCommand.CanExecute(null));
    }

    [Fact]
    public async Task Sign_out()
    {
        _f.WriteSettings("""{ "instanceUrl": "https://snow.example.local" }""");
        _f.Api.On(SessionPaths.CurrentUser, Me);
        _f.Session.Status = new SessionStatus("Running", 1, "snow.example.local");
        var page = _f.Page();
        await page.TestCommand.ExecuteAsync();
        Assert.Equal("Signed in", page.Pill.Text);
        _f.Dialogs.Answer = true;

        await page.SignOutCommand.ExecuteAsync();

        Assert.Equal(("Sign out & forget session", "Sign out and remove the Edge session of Snow MCP? Running calls fail; the next call signs in again.", "Sign out"), _f.Dialogs.Asked.Single());
        Assert.Equal([SessionOps.ForgetSession], _f.Session.Ops);
        Assert.Equal($"{Now} · Signed out. The Edge session was removed.", page.LastResult);
        Assert.Equal("Not tested yet", page.User);
        Assert.Equal("Edge closed", page.Pill.Text);
    }

    [Fact]
    public async Task Sign_out_failure_shows_the_service_error()
    {
        _f.Session.Failure = new SessionException("Edge session could not be removed: Cookies is in use.");
        _f.Dialogs.Answer = true;
        var page = _f.Page();

        await page.SignOutCommand.ExecuteAsync();

        Assert.Equal($"{Now} · Edge session could not be removed: Cookies is in use.", page.LastResult);
    }

    [Fact]
    public async Task Cancel()
    {
        _f.Dialogs.Answer = false;
        var page = _f.Page();

        await page.SignOutCommand.ExecuteAsync();

        Assert.Single(_f.Dialogs.Asked);
        Assert.Empty(_f.Session.Ops);
        Assert.Equal(0, _f.Session.StatusCalls);
    }

    [Fact]
    public void Note_visible() =>
        Assert.Equal("If the company sign-in asks for a confirmation (MFA), the Edge window appears once. Confirm there; after that it runs hidden again.",
            ConnectionPageViewModel.MfaNote);

    [Fact]
    public async Task Figures_after_a_search()
    {
        _f.WriteSettings("""{ "instanceUrl": "https://snow.example.local" }""");
        var page = _f.Page();
        await page.Catalog.LoadAsync();
        var before = page.Catalog.ItemCount;
        Assert.Equal("On connect only catalogs and categories are loaded. Items follow when a category is opened or found by search.", ConnectionPageViewModel.CacheNote);

        _f.Cache.Store(CacheBatch.Of(items: [.. Enumerable.Range(1, 3).Select(n => new ItemSummary($"e{n:D31}", $"Item {n}", null, [], [], null))]));
        page.Activate();

        Assert.Equal(before + 3, page.Catalog.ItemCount);
        page.Deactivate();
    }

    [Fact]
    public async Task Refresh()
    {
        _f.WriteSettings("""{ "instanceUrl": "https://snow.example.local" }""");
        var page = _f.Page();
        Assert.Equal("–", page.Catalog.LastRefresh);
        _f.Time.Advance(TimeSpan.FromHours(2));

        await page.RefreshCommand.ExecuteAsync();

        Assert.Equal(Now, page.Catalog.LastRefresh);
        Assert.Equal(2, page.Catalog.CatalogCount);
        Assert.Null(page.CacheError);

        _f.Api.Failure = new SessionException(SessionErrors.EdgeNotFound);
        await page.RefreshCommand.ExecuteAsync();
        Assert.Equal("Microsoft Edge not found", page.CacheError);
    }

    [Fact]
    public async Task Name_never_written()
    {
        _f.WriteSettings("""{ "instanceUrl": "https://snow.example.local" }""");
        _f.Api.On(SessionPaths.CurrentUser, Me);
        _f.Dialogs.Answer = true;
        var page = _f.Page();

        await page.TestCommand.ExecuteAsync();
        Assert.Contains("Max Muster", page.User, StringComparison.Ordinal);
        await page.SignOutCommand.ExecuteAsync();
        page.InstanceUrl = "https://other.example.local";
        await page.ConnectCommand.ExecuteAsync();
        Assert.Contains("Max Muster", page.User, StringComparison.Ordinal);

        var files = Directory.GetFiles(_f.Root, "*", SearchOption.AllDirectories);
        Assert.NotEmpty(files);
        foreach (var file in files)
        {
            Assert.DoesNotContain("Max Muster", File.ReadAllText(file), StringComparison.Ordinal);
        }
    }
}

/// <summary>Temp settings and data folders, fakes and a builder for the Connection page.</summary>
internal sealed class ConnectionFixture : IDisposable
{
    public string Root { get; } = Directory.CreateTempSubdirectory("snowmcp-connection-").FullName;

    public string SettingsFile => Path.Combine(Root, "settings", "settings.json");

    public ManualTimeProvider Time { get; } = new();

    public FakeSnowApi Api { get; } = Fixtures.Api();

    public FakeSessionControl Session { get; } = new();

    public FakeDialogs Dialogs { get; } = new();

    public CatalogCache Cache => new(Path.Combine(Root, "data", "catalog-cache.json"), Time);

    public PermissionStore Store => new(Path.Combine(Root, "data", "permissions.json"));

    public void WriteSettings(string text)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(SettingsFile)!);
        File.WriteAllText(SettingsFile, text);
    }

    public CatalogPageViewModel Catalog() => new(Settings, Api, Cache, Store, Time);

    public ConnectionPageViewModel Page(CatalogPageViewModel? catalog = null) =>
        new(Settings, new SettingsWriter(SettingsFile), Api, Session, catalog ?? Catalog(), Cache, Time, new ImmediateDispatcher(), Dialogs);

    private SnowSettings Settings() => SnowSettings.Load(SettingsFile);

    public void Dispose() => Directory.Delete(Root, true);
}

internal sealed class FakeSessionControl : ISessionControl
{
    public SessionStatus? Status { get; set; }

    public int StatusCalls { get; private set; }

    public List<string> Ops { get; } = [];

    public SessionException? Failure { get; set; }

    /// <summary>When set, status requests wait for it.</summary>
    public Task<SessionStatus?>? Gate { get; set; }

    /// <summary>When set, the stop request waits for it.</summary>
    public Task? StopGate { get; set; }

    public Task<SessionStatus?> StatusAsync(CancellationToken cancellationToken)
    {
        StatusCalls++;
        return Gate ?? Task.FromResult(Status);
    }

    public async Task StopEdgeAsync(CancellationToken cancellationToken)
    {
        Ops.Add(SessionOps.StopEdge);
        if (StopGate is not null)
        {
            await StopGate;
        }

        Fail();
        Status = Status is null ? null : Status with { State = nameof(EdgeState.Idle) };
    }

    public Task ForgetSessionAsync(CancellationToken cancellationToken)
    {
        Ops.Add(SessionOps.ForgetSession);
        Fail();
        Status = Status is null ? null : Status with { State = nameof(EdgeState.Idle) };
        return Task.CompletedTask;
    }

    private void Fail()
    {
        if (Failure is not null)
        {
            throw Failure;
        }
    }
}

internal sealed class FakeDialogs : IDialogs
{
    public bool Answer { get; set; }

    public List<(string Title, string Message, string Confirm)> Asked { get; } = [];

    public bool Confirm(string title, string message) => Confirm(title, message, "OK");

    public bool Confirm(string title, string message, string confirmText)
    {
        Asked.Add((title, message, confirmText));
        return Answer;
    }

    public void Info(string title, string message)
    {
    }

    public void ShowError(string title, string message)
    {
    }

    public string? SaveFile(string title, string defaultName, string filter) => null;

    public string? PickFolder(string title) => null;

    public void OpenUrl(string url)
    {
    }

    public void OpenFolder(string path)
    {
    }

    public void CopyText(string text)
    {
    }
}
