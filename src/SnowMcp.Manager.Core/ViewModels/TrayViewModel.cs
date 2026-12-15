using System.Globalization;
using SnowMcp.Core;
using SnowMcp.Core.Session;
using SnowMcp.Manager.Core.Mvvm;
using SnowMcp.Manager.Core.Platform;
using SnowMcp.Manager.Core.Settings;

namespace SnowMcp.Manager.Core.ViewModels;

/// <summary>A balloon the tray shows once when the sign-in needs the user (spec manager-shell, "Tray balloons").</summary>
public sealed record TrayBalloon(string Title, string Text, bool Warning);

/// <summary>
/// Tray icon, tooltip and menu of Snow MCP Manager – the same form as in every MCP server of the family (spec manager-shell,
/// "Tray icon" and "Tray menu"): sign-in state of the instance, open approval windows, approvals waiting in ServiceNow,
/// stop and resume, "Start with Windows".
/// </summary>
public sealed class TrayViewModel : ObservableObject
{
    public const string AppName = "Snow MCP Manager";
    public const string SignInWaitingTitle = "Confirm the sign-in in Edge";
    public const string SignInWaitingText = "The company sign-in asks for a confirmation in the Edge window. Click here to open the Connection page.";
    public const string EdgeMissingTitle = "Microsoft Edge not found";
    public const string EdgeMissingText = "Snow MCP needs Microsoft Edge for the ServiceNow sign-in.";

    /// <summary>How often the number of ServiceNow approvals is read.</summary>
    public static readonly TimeSpan SnowApprovalsInterval = TimeSpan.FromHours(1);

    /// <summary>Opening the menu reads the number again when the last read is older than this.</summary>
    public static readonly TimeSpan SnowApprovalsMenuAge = TimeSpan.FromMinutes(5);

    private readonly Func<SnowSettings> _settings;
    private readonly ISessionControl _session;
    private readonly Func<int> _openApprovals;
    private readonly PauseSwitch _pause;
    private readonly AutostartService _autostart;
    private readonly Func<CancellationToken, Task<int>> _countSnowApprovals;
    private readonly TimeProvider _time;
    private readonly IUiDispatcher _dispatcher;
    private SessionStatus? _status;
    private int? _snowApprovals;
    private DateTimeOffset _snowApprovalsAt = DateTimeOffset.MinValue;
    private int _counting;
    private string? _lastBalloonState;
    private string _message = "";

    public TrayViewModel(
        Func<SnowSettings> settings, ISessionControl session, Func<int> openApprovals, PauseSwitch pause, AutostartService autostart,
        Func<CancellationToken, Task<int>> countSnowApprovals, TimeProvider time, IUiDispatcher dispatcher)
    {
        _settings = settings;
        _session = session;
        _openApprovals = openApprovals;
        _pause = pause;
        _autostart = autostart;
        _countSnowApprovals = countSnowApprovals;
        _time = time;
        _dispatcher = dispatcher;
        StopAllCommand = new RelayCommand(ToggleStop);
        ToggleAutostartCommand = new RelayCommand(() => SetAutostart(!Autostart));
    }

    /// <summary>Raised on the UI thread when a balloon is due.</summary>
    public event EventHandler<TrayBalloon>? BalloonRequested;

    public RelayCommand StopAllCommand { get; }

    public RelayCommand ToggleAutostartCommand { get; }

    private bool HasInstance => _settings().Instance is not null;

    /// <summary>Header line: sign-in state and active clients, or "Server paused".</summary>
    public string Status
    {
        get
        {
            if (IsStopped)
            {
                return "Server paused";
            }

            if (!HasInstance)
            {
                return "No instance set up";
            }

            if (_status is null)
            {
                return "Ready · starts with the first call";
            }

            var clients = Math.Max(0, _status.Clients - 1);
            var active = clients switch
            {
                0 => "no client active",
                1 => "1 client active",
                _ => string.Create(CultureInfo.InvariantCulture, $"{clients} clients active"),
            };
            return $"{SessionText} · {active}";
        }
    }

    private string SessionText => _status?.State switch
    {
        nameof(EdgeState.Running) => SignInView.SignedIn,
        nameof(EdgeState.SigningIn) => SignInView.Waiting,
        nameof(EdgeState.Unavailable) => SignInView.EdgeNotFound,
        _ => SignInView.EdgeClosed,
    };

    /// <summary>The instance line: host, or "ServiceNow" without an instance.</summary>
    public string InstanceName => _settings().Instance?.Host ?? "ServiceNow";

    public StatusLevel InstanceLevel => !HasInstance || _status?.State == nameof(EdgeState.Unavailable) ? StatusLevel.Error
        : _status?.State == nameof(EdgeState.SigningIn) ? StatusLevel.Warning
        : StatusLevel.Ok;

    /// <summary>Hint on the right of the instance line.</summary>
    public string InstanceHint => !HasInstance ? "Set up instance"
        : _status?.State switch
        {
            nameof(EdgeState.Running) => SignInView.SignedIn,
            nameof(EdgeState.SigningIn) => "Confirm in Edge",
            nameof(EdgeState.Unavailable) => SignInView.EdgeNotFound,
            _ => "Starts on next call",
        };

    /// <summary>Worst state; an open approval window or a stop makes it at least Warning.</summary>
    public StatusLevel OverallLevel => InstanceLevel == StatusLevel.Ok && (OpenApprovals > 0 || IsStopped) ? StatusLevel.Warning : InstanceLevel;

    public int OpenApprovals => _openApprovals();

    /// <summary>Approval windows of this Manager (orders with "Ask"); always shown, also with 0.</summary>
    public string PendingMenuText => string.Create(CultureInfo.InvariantCulture, $"Open approvals ({OpenApprovals})");

    /// <summary>"ServiceNow approvals (3) ↗": approvals waiting for the user in ServiceNow; "(–)" when not read yet or not readable.</summary>
    public string SnowApprovalsText
    {
        get
        {
            var n = _snowApprovals switch
            {
                null => "–",
                >= SnowMcp.Core.Catalog.ApprovalClient.MaxCount => "99+",
                { } count => count.ToString(CultureInfo.InvariantCulture),
            };
            return $"ServiceNow approvals ({n}) ↗";
        }
    }

    public int? SnowApprovals => _snowApprovals;

    /// <summary>The approvals page of the configured portal, or null without an instance.</summary>
    public Uri? SnowApprovalsUrl => _settings() is { Instance: { } instance } s ? new Uri(instance, $"/{s.PortalPath}?id=approvals") : null;

    public bool IsStopped => _pause.IsPaused;

    public string StopMenuText => IsStopped ? "Resume all server instances" : "Stop all server instances";

    public bool Autostart => _autostart.IsEnabled;

    /// <summary>"Snow MCP Manager – Signed in · 1 client active" or "Snow MCP Manager – Open approvals (1)".</summary>
    public string Tooltip => OpenApprovals > 0 ? $"{AppName} – {PendingMenuText}" : $"{AppName} – {Status}";

    /// <summary>Error text when "Start with Windows" or the stop could not be changed.</summary>
    public string Message
    {
        get => _message;
        private set => Set(ref _message, value);
    }

    /// <summary>Reads the sign-in state (never starts the service) and updates the tray; raises a balloon on a new problem.</summary>
    public async Task PollAsync()
    {
        SessionStatus? status;
        try
        {
            status = await _session.StatusAsync(CancellationToken.None).ConfigureAwait(false);
        }
        catch (SessionException)
        {
            status = null;
        }

        _dispatcher.Post(() => Apply(status));
    }

    /// <summary>Applies a sign-in state; public for tests.</summary>
    public void Apply(SessionStatus? status)
    {
        _status = status;
        var state = HasInstance ? status?.State : null;
        if (state != _lastBalloonState)
        {
            _lastBalloonState = state;
            var balloon = state switch
            {
                nameof(EdgeState.SigningIn) => new TrayBalloon(SignInWaitingTitle, SignInWaitingText, true),
                nameof(EdgeState.Unavailable) => new TrayBalloon(EdgeMissingTitle, EdgeMissingText, true),
                _ => null,
            };
            if (balloon is not null)
            {
                BalloonRequested?.Invoke(this, balloon);
            }
        }

        Refresh();
    }

    /// <summary>
    /// Reads the number of approvals waiting in ServiceNow. <paramref name="maxAge"/> skips the read while the last one is
    /// younger. Skipped without an instance, while stopped, or while Edge is missing.
    /// </summary>
    public async Task RefreshSnowApprovalsAsync(TimeSpan maxAge)
    {
        if (!HasInstance || IsStopped || _status?.State == nameof(EdgeState.Unavailable)
            || _time.GetUtcNow() - _snowApprovalsAt < maxAge
            || Interlocked.Exchange(ref _counting, 1) == 1)
        {
            return;
        }

        try
        {
            int? count;
            try
            {
                count = await _countSnowApprovals(CancellationToken.None).ConfigureAwait(false);
            }
            catch (SessionException)
            {
                count = null;
            }

            var at = _time.GetUtcNow();
            _dispatcher.Post(() =>
            {
                _snowApprovals = count;
                _snowApprovalsAt = at;
                Refresh();
            });
        }
        finally
        {
            Volatile.Write(ref _counting, 0);
        }
    }

    /// <summary>Raises the change of every computed property.</summary>
    public void Refresh()
    {
        foreach (var name in new[]
        {
            nameof(Status), nameof(InstanceName), nameof(InstanceLevel), nameof(InstanceHint), nameof(OverallLevel), nameof(OpenApprovals),
            nameof(PendingMenuText), nameof(SnowApprovalsText), nameof(SnowApprovals), nameof(SnowApprovalsUrl), nameof(IsStopped),
            nameof(StopMenuText), nameof(Autostart), nameof(Tooltip),
        })
        {
            OnPropertyChanged(name);
        }
    }

    public void SetAutostart(bool enabled)
    {
        try
        {
            _autostart.Set(enabled);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException or System.Security.SecurityException)
        {
            Message = $"Start with Windows could not be changed: {ex.Message}";
        }

        Refresh();
    }

    private void ToggleStop()
    {
        try
        {
            _pause.Set(!_pause.IsPaused);
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            Message = $"Stop all server instances failed: {ex.Message}";
        }

        Refresh();
    }
}
