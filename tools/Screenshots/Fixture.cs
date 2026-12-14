using SnowMcp.Core;
using SnowMcp.Core.Approval;
using SnowMcp.Core.Catalog;
using SnowMcp.Core.Permissions;
using SnowMcp.Core.Session;
using SnowMcp.Core.Tools;
using SnowMcp.Manager.Core.Clients;
using SnowMcp.Manager.Core.Platform;
using SnowMcp.Manager.Core.Settings;
using SnowMcp.Manager.Core.ViewModels;
using SnowMcp.Manager.Platform;

namespace SnowMcp.Screenshots;

/// <summary>
/// The Manager's view models on a temporary profile with placeholder data only: instance snow.example.local, user
/// "Max Muster", catalogs "Service Catalog" and "Technical Catalog", request REQ0010001 and <c>sys_id</c>s such as
/// a0000000000000000000000000000001. ServiceNow and the session service are the in-memory <see cref="FakeSnow"/>;
/// no pipe, no Edge and no network are used.
/// </summary>
public sealed class Fixture : IDisposable
{
    public const string Host = "snow.example.local";
    public const string Instance = "https://" + Host;

    /// <summary>Placeholder user folder that replaces the temporary profile path in rendered texts.</summary>
    public const string DisplayProfile = @"C:\Users\max.muster";

    public const string ServiceCatalog = "a0000000000000000000000000000001";
    public const string TechnicalCatalog = "a0000000000000000000000000000002";
    public const string Hardware = "b0000000000000000000000000000001";
    public const string Software = "b0000000000000000000000000000002";
    public const string Accounts = "b0000000000000000000000000000003";
    public const string Onboarding = "b0000000000000000000000000000004";
    public const string Servers = "b0000000000000000000000000000005";
    public const string Office = "b0000000000000000000000000000021";
    public const string DevTools = "b0000000000000000000000000000022";
    public const string Visio = "c0000000000000000000000000000001";
    public const string Acrobat = "c0000000000000000000000000000002";
    public const string Snagit = "c0000000000000000000000000000003";
    public const string VisualStudio = "c0000000000000000000000000000004";
    public const string Rider = "c0000000000000000000000000000005";
    public const string Project = "c0000000000000000000000000000006";
    public const string Laptop = "c0000000000000000000000000000011";
    public const string Request = "d0000000000000000000000000000001";

    private readonly string _dir;

    private Fixture(string dir)
    {
        _dir = dir;
        Profile = Path.Combine(dir, "profile");
        Paths = new AppPaths(Path.Combine(Profile, "AppData", "Local", "SnowMcpData"), Path.Combine(Profile, "AppData", "Roaming", "SnowMcp", "settings.json"), "");
    }

    /// <summary>The temporary user profile; shown as <see cref="DisplayProfile"/> in the pictures.</summary>
    public string Profile { get; }

    public AppPaths Paths { get; }

    public FakeSnow Snow { get; } = new();

    public SilentDialogs Dialogs { get; } = new();

    public static Fixture Create()
    {
        var fx = new Fixture(Path.Combine(Path.GetTempPath(), "snowmcp-screenshots", Guid.NewGuid().ToString("N")));
        Directory.CreateDirectory(fx.Paths.DataDirectory);
        Directory.CreateDirectory(Path.GetDirectoryName(fx.Paths.SettingsFile)!);
        File.WriteAllText(fx.Paths.SettingsFile, $$"""
            {
              // Written by the Connection page.
              "instanceUrl": "{{Instance}}",
              "portalPath": "sp"
            }
            """);
        fx.SeedCatalog();
        fx.SeedRules();
        fx.SeedLog();
        return fx;
    }

    /// <summary>The Manager's pages as App.xaml.cs builds them, with the given settings and session status.</summary>
    public MainViewModel Manager(System.Windows.Threading.Dispatcher dispatcher, bool configured, out ConnectionPageViewModel connection,
        out LogPageViewModel log, out ClientsViewModel clients)
    {
        var time = TimeProvider.System;
        SnowSettings Settings() => configured ? SnowSettings.Load(Paths.SettingsFile) : SnowSettings.Empty;
        var cache = CatalogCache.For(Paths, time);
        var page = new CatalogPageViewModel(Settings, Snow, cache, PermissionStore.For(Paths), time);
        connection = new ConnectionPageViewModel(Settings, new SettingsWriter(Paths.SettingsFile), Snow, Snow, page, cache, time,
            new WpfDispatcher(dispatcher), Dialogs);
        log = new LogPageViewModel(new ToolCallLogReader(Paths.LogDirectory, time), Settings, cache.Snapshot, Dialogs, time);
        clients = new ClientsViewModel(new ClientSetupService(Environment()), Dialogs);
        return new MainViewModel(page,
            [ConnectionPageViewModel.Entry(connection), MainViewModel.CatalogPage(page), MainViewModel.LogPage(log), MainViewModel.ClientsPage(clients)],
            ConnectionPageViewModel.StartKey(Settings()));
    }

    /// <summary>An installed Manager in the temporary profile, with Claude Desktop and OpenCode set up.</summary>
    private ManagerEnvironment Environment()
    {
        var local = Path.Combine(Profile, "AppData", "Local");
        var env = new ManagerEnvironment
        {
            LocalAppData = local,
            AppData = Path.Combine(Profile, "AppData", "Roaming"),
            UserProfile = Profile,
            AppDirectory = Path.Combine(local, "SnowMcp", "current"),
        };
        if (!Directory.Exists(env.AppDirectory))
        {
            Directory.CreateDirectory(env.AppDirectory);
            var setup = new ClientSetupService(env);
            setup.WriteClaudeDesktop();
            setup.WriteEntry(setup.ClaudeCodeConfig, ["mcpServers", ClientSetupService.ServerName], setup.ClaudeDesktopEntry());
            setup.WriteOpenCode();
        }

        return env;
    }

    /// <summary>The approval window's request: Claude Code orders Microsoft Visio Standard for Max Muster.</summary>
    public static ApprovalRequest Approval() => new()
    {
        Client = "Claude Code",
        Tool = "snow_order_item",
        ItemSysId = Visio,
        ItemName = "Microsoft Visio Standard",
        ItemUrl = $"{Instance}/sp?id=sc_cat_item&sys_id={Visio}",
        CatalogPath = "Service Catalog / Software / Office",
        Rule = "Ask, inherited from the category Software",
        Person = "Max Muster",
        Price = "$180.00",
        Values =
        [
            new FormValue("Requested for", "Max Muster"),
            new FormValue("Edition", "Standard"),
            new FormValue("Business justification", "Process diagrams for the onboarding project"),
        ],
        CreatedAt = DateTimeOffset.UtcNow.AddSeconds(-18),
        ExpiresAt = DateTimeOffset.UtcNow.AddSeconds(103),
    };

    private void SeedCatalog()
    {
        static string Item(string id, string name, string text, string price, string category, string categoryTitle) =>
            $$"""{"sys_id":"{{id}}","name":"{{name}}","short_description":"{{text}}","price":"{{price}}","catalogs":[{"sys_id":"{{ServiceCatalog}}","title":"Service Catalog"}],"category":{"sys_id":"{{category}}","title":"{{categoryTitle}}"},"type":"item"}""";

        var visio = Item(Visio, "Microsoft Visio Standard", "Diagrams and flow charts", "$180.00", Office, "Office");
        var acrobat = Item(Acrobat, "Adobe Acrobat Pro", "Create and edit PDF files", "$240.00", Office, "Office");
        var project = Item(Project, "Microsoft Project Standard", "Project planning", "$320.00", Office, "Office");
        var snagit = Item(Snagit, "Snagit", "Screen capture", "$63.00", Software, "Software");
        var vs = Item(VisualStudio, "Visual Studio Enterprise", "IDE, enterprise licence", "$2,999.00", DevTools, "Development tools");
        var rider = Item(Rider, "JetBrains Rider", "IDE for .NET", "$470.00", DevTools, "Development tools");

        Snow.On("/api/sn_sc/servicecatalog/catalogs", $$"""
            {"result":[
              {"sys_id":"{{ServiceCatalog}}","title":"Service Catalog","description":"Hardware, software and access","has_categories":true,"has_items":true},
              {"sys_id":"{{TechnicalCatalog}}","title":"Technical Catalog","description":"For IT staff","has_categories":true,"has_items":true}
            ]}
            """);
        Snow.On($"/api/sn_sc/servicecatalog/catalogs/{ServiceCatalog}/categories", $$"""
            {"result":[
              {"sys_id":"{{Hardware}}","title":"Hardware","count":42,"subcategories":[]},
              {"sys_id":"{{Software}}","title":"Software","count":6,"subcategories":[{"sys_id":"{{Office}}","title":"Office"},{"sys_id":"{{DevTools}}","title":"Development tools"}]},
              {"sys_id":"{{Accounts}}","title":"Access & accounts","count":18,"subcategories":[]},
              {"sys_id":"{{Onboarding}}","title":"Onboarding","count":9,"subcategories":[]}
            ]}
            """);
        Snow.On($"/api/sn_sc/servicecatalog/catalogs/{TechnicalCatalog}/categories", $$"""
            {"result":[{"sys_id":"{{Servers}}","title":"Servers & storage","count":12,"subcategories":[]}]}
            """);
        Snow.On($"/api/sn_sc/servicecatalog/categories/{Software}", $$"""
            {"result":{"sys_id":"{{Software}}","title":"Software","sc_catalog":{"sys_id":"{{ServiceCatalog}}","title":"Service Catalog"},
             "subcategories":[{"sys_id":"{{Office}}","title":"Office"},{"sys_id":"{{DevTools}}","title":"Development tools"}] } }
            """);
        Snow.On($"/api/sn_sc/servicecatalog/categories/{Office}", $$"""
            {"result":{"sys_id":"{{Office}}","title":"Office","parent":{"sys_id":"{{Software}}","title":"Software"},"sc_catalog":{"sys_id":"{{ServiceCatalog}}","title":"Service Catalog"},"subcategories":[] } }
            """);
        Snow.On($"/api/sn_sc/servicecatalog/categories/{DevTools}", $$"""
            {"result":{"sys_id":"{{DevTools}}","title":"Development tools","parent":{"sys_id":"{{Software}}","title":"Software"},"sc_catalog":{"sys_id":"{{ServiceCatalog}}","title":"Service Catalog"},"subcategories":[] } }
            """);
        Snow.On($"/api/sn_sc/servicecatalog/items?sysparm_category={Software}", $$"""{"result":[{{snagit}}]}""");
        Snow.On($"/api/sn_sc/servicecatalog/items?sysparm_category={Office}", $$"""{"result":[{{visio}},{{acrobat}},{{project}}]}""");
        Snow.On($"/api/sn_sc/servicecatalog/items?sysparm_category={DevTools}", $$"""{"result":[{{vs}},{{rider}}]}""");
        Snow.On("/api/sn_sc/servicecatalog/items?sysparm_text=", $$"""{"result":[{{visio}},{{project}}]}""");
        Snow.On(SessionPaths.CurrentUser, """{"result":{"user_name":"max.muster","user_display_name":"Max Muster"}}""");
    }

    /// <summary>Technical Catalog hidden, Software with approval, Snagit ordered directly, Visual Studio Enterprise hidden.</summary>
    private void SeedRules()
    {
        var rules = new PermissionSettings();
        rules.Set(Level.Catalog, TechnicalCatalog, new LevelRule(Access.Blocked, null));
        rules.Set(Level.Category, Software, new LevelRule(null, Access.Ask));
        rules.Set(Level.Item, Snagit, new LevelRule(null, Access.Allowed));
        rules.Set(Level.Item, VisualStudio, new LevelRule(Access.Blocked, null));
        PermissionStore.For(Paths).Save(rules);
    }

    private void SeedLog()
    {
        var log = new FileToolLog(Paths.LogDirectory);
        var now = DateTime.UtcNow;
        const string Ask = "Ask, inherited from the category Software";
        var calls = new ToolCallRecord[]
        {
            new() { Time = now.AddMinutes(-1), Tool = "snow_get_request", Client = "Claude Code", Result = ToolResult.Ok, Results = 1, Ms = 820, SysId = Request },
            new() { Time = now.AddMinutes(-2), Tool = "snow_order_item", Client = "Claude Code", Result = ToolResult.Ordered, Results = 1, Ms = 41230, SysId = Visio, Rule = Ask, Asked = true, Request = "REQ0010001", RequestSysId = Request },
            new() { Time = now.AddMinutes(-3), Tool = "snow_get_item", Client = "Claude Code", Result = ToolResult.Ok, Results = 1, Ms = 640, SysId = Visio },
            new() { Time = now.AddMinutes(-4), Tool = "snow_search_items", Client = "Claude Code", Result = ToolResult.Ok, Results = 2, Ms = 910 },
            new() { Time = now.AddMinutes(-11), Tool = "snow_list_my_approvals", Client = "GitHub Copilot", Result = ToolResult.Ok, Results = 3, Ms = 1730 },
            new() { Time = now.AddMinutes(-18), Tool = "snow_order_item", Client = "OpenCode", Result = ToolResult.Denied, Results = 0, Ms = 12400, SysId = Acrobat, Rule = Ask, Asked = true, Error = "Denied by the user." },
            new() { Time = now.AddMinutes(-26), Tool = "snow_order_item", Client = "Claude Code", Result = ToolResult.Blocked, Results = 0, Ms = 310, SysId = Laptop, Rule = "Blocked, default", Error = "Ordering Standard Laptop is blocked in Snow MCP Manager (Blocked, default)." },
            new() { Time = now.AddMinutes(-34), Tool = "snow_find_user", Client = "Claude Code", Result = ToolResult.Ok, Results = 2, Ms = 450 },
            new() { Time = now.AddMinutes(-47), Tool = "snow_order_item", Client = "Claude Code", Result = ToolResult.TimedOut, Results = 0, Ms = 120050, SysId = Project, Rule = Ask, Asked = true, Error = "No answer – denied after 2 minutes." },
            new() { Time = now.AddMinutes(-63), Tool = "snow_list_my_requests", Client = "OpenCode", Result = ToolResult.Ok, Results = 4, Ms = 1120 },
            new() { Time = now.AddMinutes(-75), Tool = "snow_list_categories", Client = "GitHub Copilot", Result = ToolResult.Ok, Results = 5, Ms = 690 },
            new() { Time = now.AddMinutes(-92), Tool = "snow_search_items", Client = "Claude Code", Result = ToolResult.Error, Results = 0, Ms = 120000, Error = $"Sign-in to {Host} did not finish within 2 minutes." },
        };
        foreach (var call in calls.OrderBy(c => c.Time))
        {
            log.Write(call);
        }
    }

    public void Dispose()
    {
        try
        {
            Directory.Delete(_dir, recursive: true);
        }
        catch (IOException)
        {
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}

/// <summary>In-memory ServiceNow and session service: answers by the longest matching path prefix.</summary>
public sealed class FakeSnow : ISnowApi, ISessionControl
{
    private readonly Dictionary<string, string> _routes = new(StringComparer.Ordinal);

    /// <summary>The status the service reports; null = no service running.</summary>
    public SessionStatus? Status { get; set; }

    public FakeSnow On(string prefix, string body)
    {
        _routes[prefix] = body;
        return this;
    }

    public Task<SnowApiResponse> GetAsync(string pathAndQuery, CancellationToken cancellationToken)
    {
        var match = _routes.Keys.Where(k => pathAndQuery.StartsWith(k, StringComparison.Ordinal)).OrderByDescending(k => k.Length).FirstOrDefault();
        return Task.FromResult(match is null
            ? new SnowApiResponse(404, "application/json", """{"error":{"message":"No Record found"}}""")
            : new SnowApiResponse(200, "application/json", _routes[match]));
    }

    public Task<SnowApiResponse> PostAsync(string path, string jsonBody, CancellationToken cancellationToken) =>
        Task.FromResult(new SnowApiResponse(404, "application/json", """{"error":{"message":"No Record found"}}"""));

    public Task<SessionStatus?> StatusAsync(CancellationToken cancellationToken) => Task.FromResult(Status);

    public Task StopEdgeAsync(CancellationToken cancellationToken) => Task.CompletedTask;

    public Task ForgetSessionAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}

/// <summary>Dialogs that never show anything.</summary>
public sealed class SilentDialogs : IDialogs
{
    public bool Confirm(string title, string message) => false;

    public void Info(string title, string message) => Console.WriteLine($"[info] {title}: {message}");

    public void ShowError(string title, string message) => Console.Error.WriteLine($"[error] {title}: {message}");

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
