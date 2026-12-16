using System.Windows;
using System.Windows.Threading;
using SnowMcp.Core;
using SnowMcp.Core.Approval;
using SnowMcp.Core.Catalog;
using SnowMcp.Core.Permissions;
using SnowMcp.Core.Session;
using SnowMcp.Core.Tools;
using SnowMcp.Manager.Core.Approval;
using SnowMcp.Manager.Core.Clients;
using SnowMcp.Manager.Core.Settings;
using SnowMcp.Manager.Core.ViewModels;
using SnowMcp.Manager.Platform;
using SnowMcp.Manager.Tray;
using SnowMcp.Manager.Views;

namespace SnowMcp.Manager;

/// <summary>
/// Tray app (spec manager-shell): one instance per user, main window with "Connection" and "Catalog &amp; permissions", approval windows from
/// the Manager pipe. Exit denies open requests.
/// </summary>
public partial class App : Application, IDisposable
{
    private readonly List<ApprovalWindow> _approvals = [];
    private Mutex? _single;
    private TrayIcon? _tray;
    private TrayMenuWindow? _menu;
    private TrayViewModel? _trayVm;
    private DispatcherTimer? _trayTimer;
    private MainWindow? _main;
    private ApprovalHost? _host;
    private SessionSnowApi? _api;
    private DispatcherTimer? _retention;
    private bool _exiting;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var paths = AppPaths.FromEnvironment();
        var single = new Mutex(true, UserPipes.ManagerMutex(paths), out var first);
        if (!first)
        {
            single.Dispose();
            // Second start: ask the running Manager to show its window, then exit.
            _ = ShowOtherAndExitAsync(UserPipes.ManagerPipe(paths));
            return;
        }

        _single = single;

        var time = TimeProvider.System;
        _api = new SessionSnowApi(new NamedPipeConnector(UserPipes.SessionPipe(paths)), ServiceStarter.NextToApp(), time);
        SnowSettings Settings() => SnowSettings.Load(paths.SettingsFile);
        var cache = CatalogCache.For(paths, time);
        var dialogs = new WpfDialogs();
        var page = new CatalogPageViewModel(Settings, _api, cache, PermissionStore.For(paths), time);
        var connection = new ConnectionPageViewModel(Settings, new SettingsWriter(paths.SettingsFile), _api, _api, page, cache, time,
            new WpfDispatcher(Dispatcher), dialogs);
        var log = new LogPageViewModel(new ToolCallLogReader(paths.LogDirectory, time), Settings, cache.Snapshot, dialogs, time);
        StartLogRetention(paths.LogDirectory);
        var env = ManagerEnvironment.FromSystem();
        var clients = new ClientsViewModel(new ClientSetupService(env), dialogs);
        var vm = new MainViewModel(page,
            [ConnectionPageViewModel.Entry(connection), MainViewModel.CatalogPage(page), MainViewModel.LogPage(log), MainViewModel.ClientsPage(clients)],
            ConnectionPageViewModel.StartKey(Settings()));
        _main = new MainWindow { DataContext = vm };

        _host = new ApprovalHost(new NamedPipeAcceptor(UserPipes.ManagerPipe(paths)));
        _host.Requested += (_, r) => Dispatcher.BeginInvoke(() =>
        {
            ShowApproval(r);
            _trayVm?.Refresh();
        });
        _host.Closed += (_, id) => Dispatcher.BeginInvoke(() =>
        {
            _approvals.FirstOrDefault(w => w.RequestId == id)?.CloseQuietly();
            _trayVm?.Refresh();
        });
        _host.ShowRequested += (_, _) => Dispatcher.BeginInvoke(OpenMain);
        _host.Start();

        SessionSnowApi api = _api;
        _trayVm = new TrayViewModel(Settings, api, () => _host?.Pending.Count ?? 0, PauseSwitch.For(paths), WindowsRunKey.Autostart(),
            ct => new ApprovalClient(api, time).CountAsync(ct), time, new WpfDispatcher(Dispatcher));
        CreateTray(connection);
        _main.Footer.DataContext = Updater.CreateFooter(paths, env, dialogs, new WpfDispatcher(Dispatcher));
        if (!e.Args.Contains(AutostartService.MinimizedArgument))
        {
            OpenMain();
        }
    }

    /// <summary>Tray icon and menu (spec manager-shell): the same form as in the other MCP servers of the family.</summary>
    private void CreateTray(ConnectionPageViewModel connection)
    {
        var tray = _trayVm!;
        _tray = new TrayIcon();
        _tray.OpenRequested += (_, _) => OpenMain();
        _tray.MenuRequested += (_, _) => ShowMenu();
        _tray.BalloonClicked += (_, _) => OpenPage(ConnectionPageViewModel.Key);
        _menu = new TrayMenuWindow { DataContext = tray };
        _menu.CommandChosen += async (_, c) => await OnTrayCommandAsync(c, connection);
        tray.PropertyChanged += (_, a) =>
        {
            if (a.PropertyName is nameof(TrayViewModel.Tooltip) or nameof(TrayViewModel.OverallLevel) or nameof(TrayViewModel.IsStopped))
            {
                UpdateTrayIcon();
            }
        };
        tray.BalloonRequested += (_, b) => _tray?.ShowBalloon(b.Title, b.Text, b.Warning);
        tray.Refresh();
        UpdateTrayIcon();

        // Sign-in state every 10 s (never starts the service); the ServiceNow approvals once an hour.
        _trayTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(10) };
        _trayTimer.Tick += (_, _) =>
        {
            _ = tray.PollAsync();
            _ = tray.RefreshSnowApprovalsAsync(TrayViewModel.SnowApprovalsInterval);
        };
        _trayTimer.Start();
        _ = tray.PollAsync();
    }

    private void UpdateTrayIcon()
    {
        if (_trayVm is { } tray && _tray is not null)
        {
            _tray.SetStatus(TrayIcon.StateOf(tray), tray.Tooltip);
        }
    }

    private void ShowMenu()
    {
        if (_trayVm is { } tray)
        {
            tray.Refresh();
            _ = tray.RefreshSnowApprovalsAsync(TrayViewModel.SnowApprovalsMenuAge);
        }

        _menu?.ShowAtCursor();
    }

    private void OpenPage(string key)
    {
        OpenMain();
        (_main?.DataContext as MainViewModel)?.Navigate(key);
    }

    private async Task OnTrayCommandAsync(TrayCommand command, ConnectionPageViewModel connection)
    {
        var tray = _trayVm!;
        switch (command)
        {
            case TrayCommand.Instance:
                OpenPage(ConnectionPageViewModel.Key);
                break;
            case TrayCommand.Open:
                OpenMain();
                break;
            case TrayCommand.Approvals:
                if (_approvals.Count > 0)
                {
                    Stack();
                    foreach (var w in _approvals.ToList())
                    {
                        w.Reveal();
                    }
                }
                else
                {
                    OpenPage(MainViewModel.LogKey);
                }

                break;
            case TrayCommand.SnowApprovals:
                if (tray.SnowApprovalsUrl is { } url)
                {
                    Browser.Open(url.AbsoluteUri);
                }
                else
                {
                    OpenPage(ConnectionPageViewModel.Key);
                }

                break;
            case TrayCommand.SignIn:
                OpenPage(ConnectionPageViewModel.Key);
                await connection.SignInAgainCommand.ExecuteAsync();
                _ = tray.PollAsync();
                break;
            case TrayCommand.StopResume:
                tray.StopAllCommand.Execute(null);
                break;
            case TrayCommand.ToggleAutostart:
                tray.ToggleAutostartCommand.Execute(null);
                break;
            case TrayCommand.Exit:
                await ExitAsync();
                break;
        }
    }

    /// <summary>Log retention (spec tool-call-log): at start and once a day, in the background.</summary>
    private void StartLogRetention(string directory)
    {
        _ = Task.Run(() => ToolLogRetention.Run(directory));
        _retention = new DispatcherTimer { Interval = TimeSpan.FromHours(24) };
        _retention.Tick += (_, _) => Task.Run(() => ToolLogRetention.Run(directory));
        _retention.Start();
    }

    private async Task ShowOtherAndExitAsync(string pipe)
    {
        try
        {
            await ManagerShow.SendAsync(new NamedPipeConnector(pipe), CancellationToken.None);
        }
        catch (IOException)
        {
            // The other Manager is closing; nothing to show.
        }

        Shutdown();
    }

    private void OpenMain()
    {
        if (_main is null)
        {
            return;
        }

        var first = !_main.IsLoaded;
        _main.ShowAndActivate();
        if (_main.DataContext is MainViewModel vm)
        {
            vm.SetWindowVisible(true);
            if (first)
            {
                _ = vm.Catalog.LoadAsync();
            }
        }
    }

    private void ShowApproval(ApprovalRequest request)
    {
        var window = new ApprovalWindow(new ApprovalViewModel(request, TimeProvider.System));
        window.Answered += async (_, approved) =>
        {
            if (_host is not null)
            {
                await _host.AnswerAsync(request.RequestId, approved);
            }
        };
        window.Closed += (_, _) =>
        {
            _approvals.Remove(window);
            Stack();
        };
        // Place only once the real height is known: before Show the window has no height yet, and a guessed one
        // pushed the lower part with the buttons behind the taskbar.
        window.SizeChanged += (_, _) => Stack();
        _approvals.Add(window);
        Stack();
        window.Show();
        Stack();
    }

    /// <summary>Stacks approval windows upwards from the bottom right of the work area, near the tray.</summary>
    private void Stack()
    {
        var area = SystemParameters.WorkArea;
        var bottom = area.Bottom - 12;
        foreach (var w in _approvals)
        {
            // Never taller than the work area; the middle of the window scrolls, the buttons stay visible.
            w.MaxHeight = Math.Max(200, area.Height - 24);
            w.UpdateLayout();
            var height = double.IsNaN(w.ActualHeight) || w.ActualHeight <= 0 ? w.MaxHeight : w.ActualHeight;
            w.Left = Math.Max(area.Left, area.Right - w.Width - 12);
            w.Top = Math.Max(area.Top, bottom - height);
            bottom = w.Top - 8;
        }
    }

    private async Task ExitAsync()
    {
        if (_exiting || _main is null)
        {
            return;
        }

        if (_main.DataContext is MainViewModel vm && !UnsavedPrompt.Resolve(_main, vm.Catalog))
        {
            return;
        }

        _exiting = true;
        _trayTimer?.Stop();
        _menu?.Close();
        if (_host is not null)
        {
            await _host.DenyAllAsync();
        }

        foreach (var w in _approvals.ToList())
        {
            w.CloseQuietly();
        }

        _main.AllowClose = true;
        _main.Close();
        Shutdown();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Dispose();
        base.OnExit(e);
    }

    public void Dispose()
    {
        _retention?.Stop();
        _retention = null;
        _tray?.Dispose();
        _tray = null;
        _host?.DisposeAsync().AsTask().GetAwaiter().GetResult();
        _host = null;
        _api?.DisposeAsync().AsTask().GetAwaiter().GetResult();
        _api = null;
        if (_single is not null)
        {
            _single.ReleaseMutex();
            _single.Dispose();
            _single = null;
        }

        GC.SuppressFinalize(this);
    }
}
