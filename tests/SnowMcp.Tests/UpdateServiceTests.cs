using SnowMcp.Core;
using SnowMcp.Manager.Core.Mvvm;
using SnowMcp.Manager.Core.Updates;

namespace SnowMcp.Tests;

internal sealed class FakeUpdateBackend : IUpdateBackend
{
    public string? Available { get; set; }

    public Exception? Fail { get; set; }

    public int Applied { get; private set; }

    public Task<string?> CheckAsync(CancellationToken ct) =>
        Fail is not null ? Task.FromException<string?>(Fail) : Task.FromResult(Available);

    public Task ApplyAsync(Action<int>? progress, CancellationToken ct)
    {
        Applied++;
        return Task.CompletedTask;
    }
}

/// <summary>Spec packaging, "Updates" and "Portable package" (footer texts); copied from AzDO MCP's UpdaterStatusTests.</summary>
public class UpdateServiceTests
{
    private static readonly string Version = $"Version {ProductInfo.Version}";

    [Fact]
    public void Portable_never_offers_updates()
    {
        var s = new UpdateService(new FakeUpdateBackend { Available = "0.1.1" }, isInstalled: false);
        Assert.Equal("Portable", s.StatusText);
        Assert.False(s.CanApply);
    }

    [Fact]
    public async Task Portable_does_not_check()
    {
        var backend = new FakeUpdateBackend { Fail = new InvalidOperationException("must not be called") };
        var s = new UpdateService(backend, isInstalled: false);
        await s.CheckAsync(TestContext.Current.CancellationToken);
        Assert.Equal(UpdateState.Portable, s.State);
    }

    [Fact]
    public void Installed_without_source()
    {
        Assert.Equal("Updates: not configured", new UpdateService(null, isInstalled: true).StatusText);
    }

    [Fact]
    public async Task Up_to_date_and_available()
    {
        var backend = new FakeUpdateBackend();
        var s = new UpdateService(backend, isInstalled: true);
        await s.CheckAsync(TestContext.Current.CancellationToken);
        Assert.Equal("Updates: up to date", s.StatusText);

        backend.Available = "0.1.1";
        await s.CheckAsync(TestContext.Current.CancellationToken);
        Assert.Equal("Update available (0.1.1)", s.StatusText);
        Assert.True(s.CanApply);
    }

    [Fact]
    public async Task Apply_only_after_check()
    {
        var backend = new FakeUpdateBackend { Available = "0.1.1" };
        var s = new UpdateService(backend, isInstalled: true);
        await s.ApplyAsync(ct: TestContext.Current.CancellationToken);
        Assert.Equal(0, backend.Applied);

        await s.CheckAsync(TestContext.Current.CancellationToken);
        await s.ApplyAsync(ct: TestContext.Current.CancellationToken);
        Assert.Equal(1, backend.Applied);
    }

    [Fact]
    public async Task Check_error_is_shown()
    {
        var s = new UpdateService(new FakeUpdateBackend { Fail = new HttpRequestException("offline") }, isInstalled: true);
        await s.CheckAsync(TestContext.Current.CancellationToken);
        Assert.Equal("Updates: error", s.StatusText);
        Assert.Equal("offline", s.Error);
    }

    [Fact]
    public async Task Footer_follows_update_service_and_update_needs_confirmation()
    {
        var backend = new FakeUpdateBackend { Available = "0.1.1" };
        var updates = new UpdateService(backend, isInstalled: true);
        var dialogs = new FakeDialogs();
        var footer = new FooterViewModel(updates, dialogs, new ImmediateDispatcher());
        Assert.Equal($"{Version} · Updates: up to date", footer.Text);
        Assert.False(footer.CanUpdate);

        await updates.CheckAsync(TestContext.Current.CancellationToken);
        Assert.Equal($"{Version} · Update available (0.1.1)", footer.Text);
        Assert.True(footer.CanUpdate);

        dialogs.Answer = false;
        await footer.UpdateCommand.ExecuteAsync();
        Assert.Equal(0, backend.Applied);
        Assert.Equal("Update now", Assert.Single(dialogs.Asked).Confirm);

        dialogs.Answer = true;
        await footer.UpdateCommand.ExecuteAsync();
        Assert.Equal(1, backend.Applied);
    }

    [Fact]
    public void Portable_footer()
    {
        var footer = new FooterViewModel(new UpdateService(null, isInstalled: false), new FakeDialogs(), new ImmediateDispatcher());
        Assert.Equal($"{Version} · Portable", footer.Text);
    }

    [Theory]
    [InlineData("0.2.0-rc.1", true)]
    [InlineData("0.2.0", false)]
    [InlineData("", false)]
    public void Prerelease_installation_follows_prereleases(string installed, bool expected)
    {
        Assert.Equal(expected, UpdateSettings.IncludePrereleases(installed));
    }

    [Fact]
    public void Running_manager_checks_every_six_hours()
    {
        Assert.Equal(TimeSpan.FromHours(6), UpdateSettings.CheckInterval);
    }

    [Fact]
    public void Update_json_next_to_settings()
    {
        var dir = Directory.CreateTempSubdirectory("snowmcp-update-").FullName;
        try
        {
            var paths = new AppPaths(Path.Join(dir, "data"), Path.Join(dir, "settings.json"), "");
            Assert.Equal("github:trosinde/snow-mcp", UpdateSettings.Load(paths).Source);
            Assert.True(UpdateSettings.Load(paths).CheckOnStart);

            File.WriteAllText(Path.Join(dir, "update.json"), """{ "source": "github:owner/repo", "checkOnStart": false }""");
            var s = UpdateSettings.Load(paths);
            Assert.Equal("github:owner/repo", s.Source);
            Assert.False(s.CheckOnStart);

            File.WriteAllText(Path.Join(dir, "update.json"), "{ damaged");
            Assert.Equal(UpdateSettings.DefaultSource, UpdateSettings.Load(paths).Source);
        }
        finally
        {
            Directory.Delete(dir, true);
        }
    }
}
