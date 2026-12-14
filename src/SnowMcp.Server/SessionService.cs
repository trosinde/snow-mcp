using System.IO.Pipes;
using System.Runtime.Versioning;
using SnowMcp.Core;
using SnowMcp.Core.Edge;
using SnowMcp.Core.Session;

namespace SnowMcp.Server;

/// <summary><c>snow-mcp.exe service</c>: the per-user session service (spec session-service).</summary>
[SupportedOSPlatform("windows")]
internal static class SessionService
{
    public static async Task<int> RunAsync(AppPaths paths)
    {
        try
        {
            return await RunCoreAsync(paths).ConfigureAwait(false);
        }
#pragma warning disable CA1031 // The service has no console: every crash must reach the log.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            // Type and message only: neither carries session values (they never leave Edge).
            new FileSessionLog(paths.LogDirectory, TimeProvider.System).Write($"service failed: {ex.GetType().Name}: {ex.Message}", null, null, null, TimeSpan.Zero);
            await Console.Error.WriteLineAsync($"Session service failed: {ex.Message}").ConfigureAwait(false);
            return 1;
        }
    }

    private static async Task<int> RunCoreAsync(AppPaths paths)
    {
        using var mutex = new Mutex(true, UserPipes.SessionMutex(paths), out var createdNew);
        if (!createdNew)
        {
            return 0; // one service per user
        }

        var time = TimeProvider.System;
        var log = new FileSessionLog(paths.LogDirectory, time);
        SnowSettings Settings() => SnowSettings.Load(paths.SettingsFile);

        // Leftovers of a killed or crashed earlier run (spec "Orphaned Edge is removed on start").
        OrphanCleaner.KillEdgeUsing(paths.EdgeProfileDirectory);

        await using var edge = new EdgeHost(paths.EdgeProfileDirectory, EdgeLocator.System, time, paths.DataDirectory);
        using var stop = new CancellationTokenSource();
        using var timers = new LifecycleTimers(time, () => Settings().Timing,
            idle: () => _ = edge.StopAsync(),
            lastClientGone: () => stop.Cancel());
        var handler = new SessionHandler(edge, Settings, timers, log);
        log.Write("service started", null, null, null, TimeSpan.Zero);

        var name = UserPipes.SessionPipe(paths);
        var sessions = new List<Task>();
        while (!stop.IsCancellationRequested)
        {
            var pipe = UserPipes.CreateServer(name);
            try
            {
                await pipe.WaitForConnectionAsync(stop.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                await pipe.DisposeAsync().ConfigureAwait(false);
                break;
            }
            catch (IOException)
            {
                await pipe.DisposeAsync().ConfigureAwait(false);
                continue;
            }

            timers.ClientConnected();
            sessions.RemoveAll(t => t.IsCompleted);
            sessions.Add(ServeAsync(pipe, handler, timers, stop.Token));
        }

        await edge.StopAsync().ConfigureAwait(false);
        log.Write("service stopped", null, null, null, TimeSpan.Zero);
        return 0;
    }

    private static async Task ServeAsync(NamedPipeServerStream pipe, SessionHandler handler, LifecycleTimers timers, CancellationToken stop)
    {
        await Task.Yield();
        using var write = new SemaphoreSlim(1, 1);
        var running = new List<Task>();
        try
        {
            var reader = new SessionLineReader(pipe);
            while (await reader.ReadLineAsync(stop).ConfigureAwait(false) is { } line)
            {
                var request = SessionProtocol.Deserialize<SessionRequest>(line);
                if (request is null)
                {
                    continue;
                }

                running.Add(AnswerAsync(pipe, write, handler, request, stop));
            }
        }
        catch (Exception ex) when (ex is IOException or OperationCanceledException or InvalidDataException or System.Text.Json.JsonException)
        {
            // Client gone, service stopping or a broken message: end this connection only.
        }
        finally
        {
            try
            {
                await Task.WhenAll(running).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is IOException or OperationCanceledException or ObjectDisposedException)
            {
            }

            await pipe.DisposeAsync().ConfigureAwait(false);
            timers.ClientDisconnected();
        }
    }

    private static async Task AnswerAsync(Stream pipe, SemaphoreSlim write, SessionHandler handler, SessionRequest request, CancellationToken stop)
    {
        SessionResponse response;
        try
        {
            response = await handler.HandleAsync(request, stop).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            return;
        }
#pragma warning disable CA1031 // An unexpected failure must reach the client as an answer, never leave it waiting.
        catch (Exception ex)
#pragma warning restore CA1031
        {
            response = SessionResponse.Fail(request.Id, $"The session service failed: {ex.Message}");
        }

        await write.WaitAsync(stop).ConfigureAwait(false);
        try
        {
            await SessionProtocol.WriteAsync(pipe, response, stop).ConfigureAwait(false);
        }
        finally
        {
            write.Release();
        }
    }
}
