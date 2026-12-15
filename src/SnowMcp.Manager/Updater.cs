using SnowMcp.Core;
using SnowMcp.Manager.Core.Clients;
using SnowMcp.Manager.Core.Mvvm;
using SnowMcp.Manager.Core.Platform;
using SnowMcp.Manager.Core.Settings;
using SnowMcp.Manager.Core.Updates;
using Velopack;
using Velopack.Sources;

namespace SnowMcp.Manager;

/// <summary>Velopack behind <see cref="IUpdateBackend"/> (copied from AzDO MCP). The feed comes from update.json, else GitHub releases.</summary>
public sealed class VelopackUpdateBackend : IUpdateBackend
{
    private readonly UpdateManager _manager;
    private UpdateInfo? _pending;

    private VelopackUpdateBackend(UpdateManager manager) => _manager = manager;

    /// <summary>Null when no source is configured.</summary>
    public static VelopackUpdateBackend? Create(UpdateSettings settings, string installedVersion)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (string.IsNullOrWhiteSpace(settings.Source))
        {
            return null;
        }

        var source = settings.Source.Trim();
        IUpdateSource feed = source.StartsWith("github:", StringComparison.OrdinalIgnoreCase)
            ? new GithubSource("https://github.com/" + source["github:".Length..].Trim('/'), null, UpdateSettings.IncludePrereleases(installedVersion))
            : source.StartsWith("http", StringComparison.OrdinalIgnoreCase)
                ? new SimpleWebSource(source)
                : new SimpleFileSource(new DirectoryInfo(source));
        return new VelopackUpdateBackend(new UpdateManager(feed));
    }

    public async Task<string?> CheckAsync(CancellationToken ct)
    {
        _pending = await _manager.CheckForUpdatesAsync().ConfigureAwait(false);
        return _pending?.TargetFullRelease.Version.ToString();
    }

    public async Task ApplyAsync(Action<int>? progress, CancellationToken ct)
    {
        if (_pending is null)
        {
            return;
        }

        await _manager.DownloadUpdatesAsync(_pending, progress, ct).ConfigureAwait(false);
        // Velopack stops every process running from the install folder (snow-mcp.exe, the session service and with
        // its Job Object the Edge instance) before it swaps the files; the Manager comes back minimized in the tray.
        _manager.ApplyUpdatesAndRestart(_pending.TargetFullRelease, [AutostartService.MinimizedArgument]);
    }
}

public static class Updater
{
    /// <summary>
    /// Update service from update.json; the check at start runs in the background. Installed or portable comes from
    /// <see cref="ManagerEnvironment.IsInstalled"/> (the same answer the MCP clients page uses): only a Manager running
    /// from <c>%LOCALAPPDATA%\SnowMcp\current</c> updates; the portable zip and developer builds do not.
    /// </summary>
    public static FooterViewModel CreateFooter(AppPaths paths, ManagerEnvironment env, IDialogs dialogs, IUiDispatcher dispatcher)
    {
        ArgumentNullException.ThrowIfNull(env);
        var installed = env.IsInstalled;
        var settings = UpdateSettings.Load(paths);
        var updates = new UpdateService(installed ? VelopackUpdateBackend.Create(settings, ProductInfo.Version) : null, installed);
        var footer = new FooterViewModel(updates, dialogs, dispatcher);
        if (settings.CheckOnStart && installed)
        {
            // Silent check at start and every six hours while the Manager runs (family update standard).
            _ = updates.CheckAsync();
            var timer = new System.Windows.Threading.DispatcherTimer { Interval = UpdateSettings.CheckInterval };
            timer.Tick += (_, _) => _ = updates.CheckAsync();
            timer.Start();
        }

        return footer;
    }
}
