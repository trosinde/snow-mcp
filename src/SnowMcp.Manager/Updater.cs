using SnowMcp.Core;
using SnowMcp.Manager.Core.Mvvm;
using SnowMcp.Manager.Core.Platform;
using SnowMcp.Manager.Core.Updates;
using Velopack;
using Velopack.Sources;

namespace SnowMcp.Manager;

/// <summary>Velopack behind <see cref="IUpdateBackend"/> (copied from AzDO MCP). The feed comes from update.json.</summary>
public sealed class VelopackUpdateBackend : IUpdateBackend
{
    private readonly UpdateManager _manager;
    private UpdateInfo? _pending;

    private VelopackUpdateBackend(UpdateManager manager) => _manager = manager;

    /// <summary>Null when no source is configured.</summary>
    public static VelopackUpdateBackend? Create(UpdateSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);
        if (string.IsNullOrWhiteSpace(settings.Source))
        {
            return null;
        }

        var source = settings.Source.Trim();
        IUpdateSource feed = source.StartsWith("github:", StringComparison.OrdinalIgnoreCase)
            ? new GithubSource("https://github.com/" + source["github:".Length..].Trim('/'), null, false)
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
        _manager.ApplyUpdatesAndRestart(_pending.TargetFullRelease);
    }
}

public static class Updater
{
    /// <summary>True when Velopack installed this copy (not the portable zip, not a developer build).</summary>
    public static bool IsInstalledByVelopack()
    {
        try
        {
            var m = new UpdateManager("https://localhost.invalid/");
            return m.IsInstalled && !m.IsPortable;
        }
        catch (Exception)
        {
            return false;
        }
    }

    /// <summary>Update service from update.json; the check at start runs in the background.</summary>
    public static FooterViewModel CreateFooter(AppPaths paths, IDialogs dialogs, IUiDispatcher dispatcher)
    {
        var installed = IsInstalledByVelopack();
        var settings = UpdateSettings.Load(paths);
        var updates = new UpdateService(installed ? VelopackUpdateBackend.Create(settings) : null, installed);
        var footer = new FooterViewModel(updates, dialogs, dispatcher);
        if (settings.CheckOnStart)
        {
            _ = updates.CheckAsync();
        }

        return footer;
    }
}
