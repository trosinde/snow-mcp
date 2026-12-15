using SnowMcp.Core;
using SnowMcp.Core.Catalog;
using SnowMcp.Core.Session;
using SnowMcp.Core.Tools;
using SnowMcp.Manager.Core.Mvvm;
using SnowMcp.Manager.Core.Platform;
using SnowMcp.Manager.Core.Settings;
using SnowMcp.Manager.Core.ViewModels;

namespace SnowMcp.Tests;

/// <summary>Spec manager-shell: tray icon, tray menu, stop and resume, "Start with Windows", ServiceNow approvals.</summary>
public sealed class TrayTests : IDisposable
{
    private readonly string _root = Path.Combine(Path.GetTempPath(), "snowmcp-tray-" + Guid.NewGuid().ToString("N"));
    private readonly FakeSessionControl _session = new();
    private readonly FakeRunKey _runKey = new();
    private readonly ManualTimeProvider _time = new();
    private SnowSettings _settings = Fixtures.Settings();
    private int _open;
    private int _countCalls;
    private Func<int> _count = () => 3;

    private PauseSwitch Pause => new(_root);

    private TrayViewModel Tray() => new(() => _settings, _session, () => _open, Pause,
        new AutostartService(_runKey, @"C:\Users\x\AppData\Local\SnowMcp\current\SnowMcp.Manager.exe"),
        _ =>
        {
            _countCalls++;
            return Task.FromResult(_count());
        },
        _time, new ImmediateDispatcher());

    [Fact] // Scenario: Signed in
    public async Task Signed_in_shows_host_and_clients()
    {
        _session.Status = new SessionStatus(nameof(EdgeState.Running), 3, "snow.example.local");
        var tray = Tray();
        await tray.PollAsync();

        Assert.Equal("Signed in · 2 clients active", tray.Status);
        Assert.Equal("snow.example.local", tray.InstanceName);
        Assert.Equal("Signed in", tray.InstanceHint);
        Assert.Equal(StatusLevel.Ok, tray.OverallLevel);
        Assert.Equal("Snow MCP Manager – Signed in · 2 clients active", tray.Tooltip);
        Assert.Equal("Open approvals (0)", tray.PendingMenuText);
    }

    [Fact] // Scenario: No instance
    public void Without_instance_the_tray_is_red()
    {
        _settings = SnowSettings.Empty;
        var tray = Tray();
        tray.Apply(null);

        Assert.Equal(StatusLevel.Error, tray.OverallLevel);
        Assert.Equal("Set up instance", tray.InstanceHint);
        Assert.Equal("No instance set up", tray.Status);
        Assert.Null(tray.SnowApprovalsUrl);
    }

    [Fact] // Scenario: Sign-in waits for a confirmation
    public void Waiting_for_confirmation_is_yellow_and_shows_one_balloon()
    {
        var tray = Tray();
        var balloons = new List<TrayBalloon>();
        tray.BalloonRequested += (_, b) => balloons.Add(b);
        var waiting = new SessionStatus(nameof(EdgeState.SigningIn), 1, "snow.example.local");

        tray.Apply(waiting);
        tray.Apply(waiting);

        Assert.Equal(StatusLevel.Warning, tray.OverallLevel);
        Assert.Equal("Confirm in Edge", tray.InstanceHint);
        Assert.Equal(TrayViewModel.SignInWaitingTitle, Assert.Single(balloons).Title);

        tray.Apply(new SessionStatus(nameof(EdgeState.Unavailable), 1, "snow.example.local"));
        Assert.Equal(StatusLevel.Error, tray.OverallLevel);
        Assert.Equal(TrayViewModel.EdgeMissingTitle, balloons[^1].Title);
    }

    [Fact] // Scenario: Approval window open
    public void Open_approval_window_makes_the_tray_yellow()
    {
        _open = 1;
        var tray = Tray();
        tray.Apply(null);

        Assert.Equal(StatusLevel.Warning, tray.OverallLevel);
        Assert.Equal("Open approvals (1)", tray.PendingMenuText);
        Assert.Equal("Snow MCP Manager – Open approvals (1)", tray.Tooltip);
    }

    [Fact] // Scenario: Stop and resume
    public async Task Stop_and_resume_all_server_instances()
    {
        var tray = Tray();
        Assert.Equal("Stop all server instances", tray.StopMenuText);

        tray.StopAllCommand.Execute(null);
        Assert.True(Pause.IsPaused);
        Assert.True(tray.IsStopped);
        Assert.Equal("Resume all server instances", tray.StopMenuText);
        Assert.Equal("Server paused", tray.Status);

        var executor = new ToolExecutor(() => Fixtures.Settings(), new FakeSnowApi(), new ListCache(), new ListToolLog(), paused: () => Pause.IsPaused);
        var result = await executor.ExecuteAsync("snow_list_categories", null, TestContext.Current.CancellationToken);
        Assert.True(result.IsError);
        Assert.Equal(PauseSwitch.PausedText, result.Text);

        tray.StopAllCommand.Execute(null);
        Assert.False(Pause.IsPaused);
        Assert.Equal("Stop all server instances", tray.StopMenuText);
    }

    [Fact] // Scenario: Start with Windows
    public void Start_with_windows_writes_the_run_key()
    {
        var tray = Tray();
        Assert.False(tray.Autostart);

        tray.ToggleAutostartCommand.Execute(null);
        Assert.True(tray.Autostart);
        Assert.Equal("\"C:\\Users\\x\\AppData\\Local\\SnowMcp\\current\\SnowMcp.Manager.exe\" --minimized", _runKey.Values[AutostartService.ValueName]);

        tray.ToggleAutostartCommand.Execute(null);
        Assert.False(tray.Autostart);
        Assert.Empty(_runKey.Values);
    }

    [Fact] // Scenario: ServiceNow approvals
    public async Task ServiceNow_approvals_are_counted_at_most_once_an_hour()
    {
        var tray = Tray();
        Assert.Equal("ServiceNow approvals (–) ↗", tray.SnowApprovalsText);
        Assert.Equal("https://snow.example.local/sp?id=approvals", tray.SnowApprovalsUrl?.AbsoluteUri);

        await tray.RefreshSnowApprovalsAsync(TrayViewModel.SnowApprovalsInterval);
        Assert.Equal("ServiceNow approvals (3) ↗", tray.SnowApprovalsText);

        await tray.RefreshSnowApprovalsAsync(TrayViewModel.SnowApprovalsInterval);
        Assert.Equal(1, _countCalls);

        _time.Advance(TimeSpan.FromHours(1));
        _count = () => 120;
        await tray.RefreshSnowApprovalsAsync(TrayViewModel.SnowApprovalsInterval);
        Assert.Equal("ServiceNow approvals (99+) ↗", tray.SnowApprovalsText);
    }

    [Fact] // Scenario: ServiceNow approvals not readable
    public async Task ServiceNow_approvals_show_a_dash_when_not_readable()
    {
        _count = () => throw new SessionException("Not signed in.");
        var tray = Tray();
        await tray.RefreshSnowApprovalsAsync(TimeSpan.Zero);
        Assert.Equal("ServiceNow approvals (–) ↗", tray.SnowApprovalsText);
    }

    [Fact]
    public async Task Approval_count_reads_only_sys_ids_of_own_and_delegated_approvals()
    {
        const string table = "/api/now/table/";
        var api = new FakeSnowApi()
            .On(table + "sys_user_delegate?", "delegations.json")
            .On(table + "sysapproval_approver?", "pending-approvals.json");

        var count = await new ApprovalClient(api, _time).CountAsync(TestContext.Current.CancellationToken);

        Assert.Equal(3, count);
        var call = api.Calls.Single(c => c.StartsWith(table + "sysapproval_approver?", StringComparison.Ordinal));
        Assert.Contains("sysparm_fields=sys_id&", call, StringComparison.Ordinal);
        Assert.Contains("sysparm_limit=" + ApprovalClient.MaxCount, call, StringComparison.Ordinal);
    }

    public void Dispose()
    {
        if (Directory.Exists(_root))
        {
            Directory.Delete(_root, true);
        }
    }

    private sealed class FakeRunKey : IRunKey
    {
        public Dictionary<string, string> Values { get; } = [];

        public string? ReadValue(string name) => Values.GetValueOrDefault(name);

        public void WriteValue(string name, string value) => Values[name] = value;

        public void DeleteValue(string name) => Values.Remove(name);
    }
}
