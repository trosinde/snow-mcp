using SnowMcp.Core;
using SnowMcp.Core.Session;

namespace SnowMcp.Server;

/// <summary><c>snow-mcp.exe check</c>: reads the current user through the service and reports only success or failure.</summary>
internal static class CheckCommand
{
    public const string CurrentUserPath = "/api/now/ui/user/current_user";

    public static async Task<int> RunAsync(AppPaths paths, IPipeConnector connector, IServiceStarter starter, TextWriter error, CancellationToken cancellationToken)
    {
        try
        {
            await using var client = await SessionClient.ConnectAsync(connector, starter, TimeProvider.System, cancellationToken).ConfigureAwait(false);
            var response = await client.SendAsync(new SessionRequest { Op = SessionOps.Call, Method = "GET", Path = CurrentUserPath }, cancellationToken)
                .ConfigureAwait(false);
            if (!response.Ok)
            {
                await error.WriteLineAsync(response.Error).ConfigureAwait(false);
                return 1;
            }

            if (response.Status != 200)
            {
                await error.WriteLineAsync($"ServiceNow answered {response.Status} for the current user.").ConfigureAwait(false);
                return 1;
            }

            var host = SnowSettings.Load(paths.SettingsFile).Instance?.Host ?? "the instance";
            await error.WriteLineAsync(SessionErrors.Connected(host)).ConfigureAwait(false);
            return 0;
        }
        catch (SessionException ex)
        {
            await error.WriteLineAsync(ex.Message).ConfigureAwait(false);
            return 1;
        }
    }
}
