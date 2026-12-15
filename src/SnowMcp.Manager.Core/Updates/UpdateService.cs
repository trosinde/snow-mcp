using System.Text.Json;
using SnowMcp.Core;
using SnowMcp.Manager.Core.Mvvm;
using SnowMcp.Manager.Core.Platform;
using SnowMcp.Manager.Core.ViewModels;

namespace SnowMcp.Manager.Core.Updates;

/// <summary>
/// Content of <c>update.json</c> next to <c>settings.json</c> (spec packaging, "Updates"; copied from AzDO MCP).
/// No feed is built in.
/// </summary>
public sealed class UpdateSettings
{
    public const string FileName = "update.json";

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Velopack release folder (https://… or a local or UNC path) or <c>github:owner/repo</c>.</summary>
    /// <summary>Feed without update.json: the GitHub releases of this repository (family update standard).</summary>
    public const string DefaultSource = "github:trosinde/snow-mcp";

    /// <summary>How often the running Manager checks again after the check at start.</summary>
    public static readonly TimeSpan CheckInterval = TimeSpan.FromHours(6);

    /// <summary>Velopack release folder, web address or "github:owner/repo"; "" turns updates off.</summary>
    public string? Source { get; set; } = DefaultSource;

    /// <summary>A prerelease installation (version with '-') also follows prereleases; a regular one does not.</summary>
    public static bool IncludePrereleases(string installedVersion) =>
        !string.IsNullOrEmpty(installedVersion) && installedVersion.Contains('-', StringComparison.Ordinal);

    public bool CheckOnStart { get; set; } = true;

    /// <summary>The settings in the folder of <paramref name="paths"/>' settings file; defaults when missing or damaged.</summary>
    public static UpdateSettings Load(AppPaths paths)
    {
        ArgumentNullException.ThrowIfNull(paths);
        var file = Path.Join(Path.GetDirectoryName(paths.SettingsFile) ?? ".", FileName);
        try
        {
            return File.Exists(file) ? JsonSerializer.Deserialize<UpdateSettings>(File.ReadAllText(file), Json) ?? new() : new();
        }
        catch (Exception ex) when (ex is JsonException or IOException or UnauthorizedAccessException)
        {
            return new();
        }
    }
}

/// <summary>What the Velopack integration provides; faked in tests.</summary>
public interface IUpdateBackend
{
    /// <summary>Newer version available, or null.</summary>
    Task<string?> CheckAsync(CancellationToken ct);

    /// <summary>Downloads and applies; the process restarts afterwards.</summary>
    Task ApplyAsync(Action<int>? progress, CancellationToken ct);
}

public enum UpdateState
{
    Portable,
    NotConfigured,
    Checking,
    UpToDate,
    Available,
    Applying,
    Failed,
}

/// <summary>Update status for the footer and "Update now" (spec packaging, "Updates").</summary>
public sealed class UpdateService : ObservableObject
{
    private readonly IUpdateBackend? _backend;
    private UpdateState _state;
    private string? _availableVersion;
    private string? _error;

    /// <summary>Starts as Portable, NotConfigured or UpToDate (before the first check).</summary>
    /// <param name="backend">Null when no source is configured or the copy is not installed.</param>
    /// <param name="isInstalled">Whether Velopack installed this copy (false: portable zip or developer build).</param>
    public UpdateService(IUpdateBackend? backend, bool isInstalled)
    {
        _backend = backend;
        _state = !isInstalled ? UpdateState.Portable : backend is null ? UpdateState.NotConfigured : UpdateState.UpToDate;
    }

    public UpdateState State
    {
        get => _state;
        private set
        {
            if (Set(ref _state, value))
            {
                OnPropertyChanged(nameof(StatusText));
                OnPropertyChanged(nameof(CanApply));
            }
        }
    }

    public string? AvailableVersion => _availableVersion;

    public string? Error => _error;

    public bool CanApply => State == UpdateState.Available;

    /// <summary>Text after "Version x.y.z · " in the navigation footer.</summary>
    public string StatusText => State switch
    {
        UpdateState.Portable => "Portable",
        UpdateState.NotConfigured => "Updates: not configured",
        UpdateState.Checking => "Updates: checking …",
        UpdateState.UpToDate => "Updates: up to date",
        UpdateState.Available => $"Update available ({_availableVersion})",
        UpdateState.Applying => "Installing update …",
        _ => "Updates: error",
    };

    public async Task CheckAsync(CancellationToken ct = default)
    {
        if (_backend is null || State is UpdateState.Portable or UpdateState.Applying)
        {
            return;
        }

        State = UpdateState.Checking;
        try
        {
            _availableVersion = await _backend.CheckAsync(ct).ConfigureAwait(false);
            _error = null;
            State = _availableVersion is null ? UpdateState.UpToDate : UpdateState.Available;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _error = ex.Message;
            State = UpdateState.Failed;
        }
    }

    /// <summary>Only after the user confirmed; the backend restarts the Manager.</summary>
    public async Task ApplyAsync(Action<int>? progress = null, CancellationToken ct = default)
    {
        if (_backend is null || State != UpdateState.Available)
        {
            return;
        }

        State = UpdateState.Applying;
        try
        {
            await _backend.ApplyAsync(progress, ct).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _error = ex.Message;
            State = UpdateState.Failed;
        }
    }
}

/// <summary>Footer of the navigation: version and update status; "Update available" is a link that asks first.</summary>
public sealed class FooterViewModel : ObservableObject
{
    public const string ConfirmTitle = "Update available";

    private readonly UpdateService _updates;
    private readonly IDialogs _dialogs;

    public FooterViewModel(UpdateService updates, IDialogs dialogs, IUiDispatcher dispatcher)
    {
        ArgumentNullException.ThrowIfNull(updates);
        ArgumentNullException.ThrowIfNull(dispatcher);
        _updates = updates;
        _dialogs = dialogs;
        UpdateCommand = new AsyncCommand(ApplyAsync, () => _updates.CanApply, ex => _dialogs.ShowError("Update failed", ex.Message));
        _updates.PropertyChanged += (_, _) => dispatcher.Post(() =>
        {
            OnPropertyChanged(nameof(Text));
            OnPropertyChanged(nameof(CanUpdate));
            UpdateCommand.RaiseCanExecuteChanged();
        });
    }

    /// <summary>For example "Version 0.1.0 · Updates: up to date" or "Version 0.1.0 · Portable".</summary>
    public string Text => $"{MainViewModel.FooterVersion} · {_updates.StatusText}";

    public bool CanUpdate => _updates.CanApply;

    /// <summary>Click on "Update available" in the footer.</summary>
    public AsyncCommand UpdateCommand { get; }

    private async Task ApplyAsync()
    {
        if (!_updates.CanApply)
        {
            return;
        }

        if (!_dialogs.Confirm(ConfirmTitle,
                $"Install version {_updates.AvailableVersion}?\n\nRunning snow-mcp.exe processes and their Edge are stopped; the MCP clients start them again on the next call. The Manager restarts in the tray afterwards.",
                "Update now"))
        {
            return;
        }

        await _updates.ApplyAsync().ConfigureAwait(true);
        if (_updates.State == UpdateState.Failed)
        {
            _dialogs.ShowError("Update failed", _updates.Error ?? "unknown error");
        }
    }
}
