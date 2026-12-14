using System.Globalization;
using System.Text.Json;
using System.Text.Json.Nodes;
using SnowMcp.Core.Catalog;
using SnowMcp.Core.Session;
using SnowMcp.Manager.Core.Mvvm;
using SnowMcp.Manager.Core.Platform;
using SnowMcp.Manager.Core.Settings;

namespace SnowMcp.Manager.Core.ViewModels;

/// <summary>
/// Page "Connection" (spec connection-page, design D1–D9 of add-connection-page): sets the instance, shows and controls
/// the sign-in of the session service and shows the catalog cache figures. The user's display name stays in memory.
/// </summary>
public sealed class ConnectionPageViewModel : ObservableObject, IActivatablePage
{
    public const string Key = "connection";
    public const string PageTitle = "Connection";
    public const string Intro = "Enter the instance once. Sign-in runs on its own through your Edge profile; no password, no API key.";
    public const string UrlHint = "https://<instance>.service-now.com";
    public const string BadUrl = "Enter the URL as https://<host>, without a path.";
    public const string BadPortal = "Portal path: 1 to 40 letters, digits, - or _.";
    public const string HowText = "Hidden Edge window, company sign-in, no click needed";
    public const string SessionStoredText = "In the Edge profile of Snow MCP · cookies never leave Edge";
    public const string NotTestedYet = "Not tested yet";
    public const string NameNotReadable = "Name not readable";
    public const string FromEdgeSession = " · from the Edge session";
    public const string MfaNote = "If the company sign-in asks for a confirmation (MFA), the Edge window appears once. Confirm there; after that it runs hidden again.";
    public const string CacheNote = "On connect only catalogs and categories are loaded. Items follow when a category is opened or found by search.";
    public const string SignOutTitle = "Sign out & forget session";
    public const string SignOutQuestion = "Sign out and remove the Edge session of Snow MCP? Running calls fail; the next call signs in again.";
    public const string SignOutConfirm = "Sign out";
    public const string SignedOut = "Signed out. The Edge session was removed.";

    /// <summary>Status poll interval while the page is shown.</summary>
    public static readonly TimeSpan PollInterval = TimeSpan.FromSeconds(5);

    private readonly Func<SnowSettings> _settings;
    private readonly SettingsWriter _writer;
    private readonly ISnowApi _api;
    private readonly ISessionControl _session;
    private readonly CatalogCache _cache;
    private readonly TimeProvider _time;
    private readonly IUiDispatcher _dispatcher;
    private readonly IDialogs _dialogs;
    private ITimer? _timer;
    private volatile bool _active;
    private int _polling;
    private bool _busy;
    private string _instanceUrl;
    private string _portalPath;
    private string? _instanceMessage;
    private string? _cacheError;
    private string _user = NotTestedYet;
    private string _lastResult = "–";
    private SignInView _signIn;

    public ConnectionPageViewModel(
        Func<SnowSettings> settings, SettingsWriter writer, ISnowApi api, ISessionControl session, CatalogPageViewModel catalog,
        CatalogCache cache, TimeProvider time, IUiDispatcher dispatcher, IDialogs dialogs)
    {
        ArgumentNullException.ThrowIfNull(settings);
        ArgumentNullException.ThrowIfNull(catalog);
        _settings = settings;
        _writer = writer;
        _api = api;
        _session = session;
        Catalog = catalog;
        _cache = cache;
        _time = time;
        _dispatcher = dispatcher;
        _dialogs = dialogs;

        var current = settings();
        _instanceUrl = current.Instance?.GetLeftPart(UriPartial.Authority) ?? "";
        _portalPath = current.PortalPath;
        _signIn = SignInView.From(null, current.Instance is not null);

        ConnectCommand = new AsyncCommand(ConnectAsync, () => !Busy, Fail);
        TestCommand = new AsyncCommand(() => RunAsync(TestAsync), () => !Busy && HasInstance, Fail);
        SignInAgainCommand = new AsyncCommand(() => RunAsync(SignInAgainAsync), () => !Busy && HasInstance, Fail);
        SignOutCommand = new AsyncCommand(SignOutAsync, () => !Busy, Fail);
        RefreshCommand = new AsyncCommand(() => RunAsync(RefreshAsync), () => !Busy && HasInstance && Catalog.RefreshCommand.CanExecute(null), Fail);
        Catalog.RefreshCommand.CanExecuteChanged += (_, _) => RefreshCommand.RaiseCanExecuteChanged();
    }

    /// <summary>Navigation entry of this page.</summary>
    public static PageEntry Entry(ConnectionPageViewModel page) => new(new NavItem(Key, PageTitle, "plug"), page);

    /// <summary>Spec manager-shell "Main window": Connection while no instance is configured, otherwise the catalog.</summary>
    public static string StartKey(SnowSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        return settings.Instance is null ? Key : MainViewModel.CatalogKey;
    }

    /// <summary>The catalog page; its figures and Refresh are shown in the card "Catalog cache".</summary>
    public CatalogPageViewModel Catalog { get; }

    public AsyncCommand ConnectCommand { get; }

    public AsyncCommand TestCommand { get; }

    public AsyncCommand SignInAgainCommand { get; }

    public AsyncCommand SignOutCommand { get; }

    public AsyncCommand RefreshCommand { get; }

    public bool HasInstance => _settings().Instance is not null;

    public string InstanceUrl
    {
        get => _instanceUrl;
        set
        {
            if (Set(ref _instanceUrl, value ?? ""))
            {
                OnPropertyChanged(nameof(ShowUrlHint));
            }
        }
    }

    public bool ShowUrlHint => InstanceUrl.Length == 0;

    public string PortalPath
    {
        get => _portalPath;
        set => Set(ref _portalPath, value ?? "");
    }

    /// <summary>Validation, save error or result of "Connect &amp; load catalog".</summary>
    public string? InstanceMessage
    {
        get => _instanceMessage;
        private set => Set(ref _instanceMessage, value);
    }

    public string? CacheError
    {
        get => _cacheError;
        private set => Set(ref _cacheError, value);
    }

    public Pill Pill => _signIn.Pill;

    public string EdgeText => _signIn.Edge;

    public string ServiceText => _signIn.Service;

    /// <summary>Row "User": the display name only on screen, never logged or written.</summary>
    public string User
    {
        get => _user;
        private set => Set(ref _user, value);
    }

    public string LastResult
    {
        get => _lastResult;
        private set => Set(ref _lastResult, value);
    }

    public bool Busy
    {
        get => _busy;
        private set
        {
            if (Set(ref _busy, value))
            {
                RaiseCommands();
            }
        }
    }

    public void Activate()
    {
        _active = true;
        Catalog.ReloadFigures();
        RaiseCommands();
        _timer ??= _time.CreateTimer(_ => _ = PollAsync(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _ = PollAsync();
    }

    public void Deactivate()
    {
        _active = false;
        _timer?.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
    }

    /// <summary>Asks the service for its status (never starts it); skipped while a poll runs; re-armed while shown.</summary>
    public async Task PollAsync()
    {
        if (Interlocked.Exchange(ref _polling, 1) == 1)
        {
            return;
        }

        try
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

            var view = SignInView.From(status, HasInstance);
            _dispatcher.Post(() => ShowSignIn(view));
        }
        finally
        {
            Volatile.Write(ref _polling, 0);
            if (_active)
            {
                _timer?.Change(PollInterval, Timeout.InfiniteTimeSpan);
            }
        }
    }

    private void ShowSignIn(SignInView view)
    {
        if (_signIn == view)
        {
            return;
        }

        _signIn = view;
        OnPropertyChanged(nameof(Pill));
        OnPropertyChanged(nameof(EdgeText));
        OnPropertyChanged(nameof(ServiceText));
    }

    private async Task ConnectAsync()
    {
        InstanceMessage = null;
        var before = _settings();
        var instance = SnowSettings.ParseInstance(InstanceUrl, before.AllowLoopbackHttp);
        if (instance is null)
        {
            InstanceMessage = BadUrl;
            return;
        }

        var portal = PortalPath.Trim();
        if (!SnowSettings.IsPortalPath(portal))
        {
            InstanceMessage = BadPortal;
            return;
        }

        await RunAsync(async () =>
        {
            var url = instance.GetLeftPart(UriPartial.Authority);
            if (_writer.Save(url, portal) is { } error)
            {
                InstanceMessage = error;
                return;
            }

            InstanceUrl = url;
            PortalPath = portal;
            if (!string.Equals(before.Instance?.Authority, instance.Authority, StringComparison.OrdinalIgnoreCase))
            {
                // The cache is not keyed by instance (design D9); permission rules stay.
                if (!_cache.Clear())
                {
                    InstanceMessage = "Catalog cache could not be emptied.";
                }

                User = NotTestedYet;
            }

            RaiseCommands();
            var (ok, text) = await TestCoreAsync();
            InstanceMessage = text;
            if (!ok)
            {
                return;
            }

            await Catalog.LoadAsync();
            if (Catalog.Error is { } loadError)
            {
                InstanceMessage = loadError;
            }
        });
    }

    private async Task TestAsync() => await TestCoreAsync();

    private async Task SignInAgainAsync()
    {
        try
        {
            await _session.StopEdgeAsync(CancellationToken.None);
        }
        catch (SessionException ex)
        {
            LastResult = Stamp(ex.Message);
            return;
        }

        await TestCoreAsync();
    }

    private async Task SignOutAsync()
    {
        if (!_dialogs.Confirm(SignOutTitle, SignOutQuestion, SignOutConfirm))
        {
            return;
        }

        await RunAsync(async () =>
        {
            try
            {
                await _session.ForgetSessionAsync(CancellationToken.None);
                LastResult = Stamp(SignedOut);
            }
            catch (SessionException ex)
            {
                LastResult = Stamp(ex.Message);
            }

            User = NotTestedYet;
        });
    }

    private async Task RefreshAsync()
    {
        await Catalog.RefreshCommand.ExecuteAsync();
        CacheError = Catalog.Error;
    }

    /// <summary>Reads the current user through the session service, like <c>snow-mcp.exe check</c>.</summary>
    private async Task<(bool Ok, string Text)> TestCoreAsync()
    {
        string text;
        var ok = false;
        try
        {
            var response = await _api.GetAsync(SessionPaths.CurrentUser, CancellationToken.None);
            if (response.Status == 200)
            {
                ok = true;
                text = SessionErrors.Connected(_settings().Instance?.Host ?? "the instance");
                User = DisplayName(response.Body) is { } name ? name + FromEdgeSession : NameNotReadable;
            }
            else
            {
                text = string.Create(CultureInfo.InvariantCulture, $"ServiceNow answered {response.Status} for the current user.");
            }
        }
        catch (SessionException ex)
        {
            text = ex.Message;
        }

        LastResult = Stamp(text);
        return (ok, text);
    }

    private static string? DisplayName(string body)
    {
        try
        {
            return JsonNode.Parse(body)?["result"]?["user_display_name"] is JsonValue v && v.TryGetValue<string>(out var name) && name.Trim().Length > 0
                ? name.Trim()
                : null;
        }
        catch (JsonException)
        {
            return null;
        }
        catch (InvalidOperationException)
        {
            return null;
        }
    }

    /// <summary>Runs one action of the page with all session buttons disabled, then asks for the status.</summary>
    private async Task RunAsync(Func<Task> work)
    {
        Busy = true;
        try
        {
            await work();
        }
        finally
        {
            Busy = false;
        }

        await PollAsync();
    }

    private string Stamp(string text) => _time.GetLocalNow().ToString("HH:mm", CultureInfo.InvariantCulture) + " · " + text;

    private void RaiseCommands()
    {
        ConnectCommand.RaiseCanExecuteChanged();
        TestCommand.RaiseCanExecuteChanged();
        SignInAgainCommand.RaiseCanExecuteChanged();
        SignOutCommand.RaiseCanExecuteChanged();
        RefreshCommand.RaiseCanExecuteChanged();
    }

    private void Fail(Exception ex) => LastResult = Stamp(ex.Message);
}
