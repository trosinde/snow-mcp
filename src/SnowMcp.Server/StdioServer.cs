using System.Runtime.Versioning;
using Microsoft.Extensions.Logging.Abstractions;
using ModelContextProtocol.Server;
using SnowMcp.Core;
using SnowMcp.Core.Approval;
using SnowMcp.Core.Catalog;
using SnowMcp.Core.Permissions;
using SnowMcp.Core.Session;
using SnowMcp.Core.Tools;

namespace SnowMcp.Server;

/// <summary><c>snow-mcp.exe --stdio</c>: the MCP server <c>servicenow</c>. stdout belongs to the transport.</summary>
[SupportedOSPlatform("windows")]
internal static class StdioServer
{
    public static async Task<int> RunAsync(AppPaths paths)
    {
        // Retention of old log files (spec tool-call-log); in the background, never on stdout.
        _ = Task.Run(() => ToolLogRetention.Run(paths.LogDirectory));
        var log = new FileToolLog(paths.LogDirectory);
        var cache = CatalogCache.For(paths, TimeProvider.System, message => Console.Error.WriteLine(message));
        await using var api = new SessionSnowApi(new NamedPipeConnector(UserPipes.SessionPipe(paths)), new ServiceStarter(), TimeProvider.System);
        var permissions = PermissionStore.For(paths);
        // Approvals for "Ask" orders go to Snow MCP Manager; the gate connects on the first request only.
        await using var approvals = new ApprovalGate(
            new NamedPipeConnector(UserPipes.ManagerPipe(paths)), SnowSettings.Load(paths.SettingsFile).Timing.Approval, version: ProductInfo.Version);
        var pause = PauseSwitch.For(paths);
        var executor = new ToolExecutor(() => SnowSettings.Load(paths.SettingsFile), api, cache, log, permissions.Load, approvals: approvals,
            paused: () => pause.IsPaused);

        if (SnowSettings.Load(paths.SettingsFile).Instance is null)
        {
            Console.Error.WriteLine(SessionErrors.NoInstance);
        }

        using var cts = new CancellationTokenSource();
        Console.CancelKeyPress += (_, e) =>
        {
            e.Cancel = true;
            cts.Cancel();
        };

        var transport = new StdioServerTransport(ProductInfo.ServerName, NullLoggerFactory.Instance);
        await using var server = McpServer.Create(transport, McpSetup.CreateOptions(executor), NullLoggerFactory.Instance);
        try
        {
            await server.RunAsync(cts.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
        }

        return 0;
    }
}
