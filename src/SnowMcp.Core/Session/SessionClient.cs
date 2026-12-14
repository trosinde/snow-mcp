using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;

namespace SnowMcp.Core.Session;

public interface IPipeConnector
{
    /// <returns>The connected stream, or null when no service listens.</returns>
    Task<Stream?> TryConnectAsync(TimeSpan timeout, CancellationToken cancellationToken);
}

public interface IServiceStarter
{
    void Start();
}

/// <summary>
/// Connection of <c>snow-mcp.exe</c> to the session service (spec "Clients start the service"): connects, starts the
/// service when none listens, and proves it answers a ping within 15 s. Requests on one connection run side by side:
/// answers are matched by id, so a status request does not wait behind a call that waits for a sign-in.
/// </summary>
public sealed class SessionClient : IAsyncDisposable
{
    public static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(15);

    private readonly Stream _stream;
    private readonly SemaphoreSlim _write = new(1, 1);
    private readonly ConcurrentDictionary<long, TaskCompletionSource<SessionResponse>> _pending = new();
    private readonly CancellationTokenSource _stop = new();
    private readonly Task _readLoop;
    private volatile string? _closed;
    private long _nextId;

    private SessionClient(Stream stream)
    {
        _stream = stream;
        _readLoop = Task.Run(ReadLoopAsync);
    }

    public static async Task<SessionClient> ConnectAsync(IPipeConnector connector, IServiceStarter starter, TimeProvider time, CancellationToken cancellationToken)
    {
        var deadline = time.GetUtcNow() + StartTimeout;
        var stream = await connector.TryConnectAsync(TimeSpan.FromSeconds(1), cancellationToken).ConfigureAwait(false);
        if (stream is null)
        {
            try
            {
                starter.Start();
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                throw new SessionException(SessionErrors.NoAnswer(ex.Message), ex);
            }

            while (stream is null && time.GetUtcNow() < deadline)
            {
                stream = await connector.TryConnectAsync(TimeSpan.FromSeconds(1), cancellationToken).ConfigureAwait(false);
                if (stream is null)
                {
                    await Task.Delay(TimeSpan.FromMilliseconds(200), time, cancellationToken).ConfigureAwait(false);
                }
            }

            if (stream is null)
            {
                throw new SessionException(SessionErrors.NoAnswer("the pipe did not open"));
            }
        }

        return await PingAsync(stream, deadline, time, cancellationToken).ConfigureAwait(false);
    }

    /// <summary>Connects to a running service within 1 s; null when none listens. Never starts the service.</summary>
    public static async Task<SessionClient?> TryConnectRunningAsync(IPipeConnector connector, TimeProvider time, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(connector);
        ArgumentNullException.ThrowIfNull(time);
        var deadline = time.GetUtcNow() + StartTimeout;
        var stream = await connector.TryConnectAsync(TimeSpan.FromSeconds(1), cancellationToken).ConfigureAwait(false);
        return stream is null ? null : await PingAsync(stream, deadline, time, cancellationToken).ConfigureAwait(false);
    }

    private static async Task<SessionClient> PingAsync(Stream stream, DateTimeOffset deadline, TimeProvider time, CancellationToken cancellationToken)
    {
        var client = new SessionClient(stream);
        try
        {
            var left = deadline - time.GetUtcNow();
            using var ping = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            ping.CancelAfter(left > TimeSpan.FromSeconds(5) ? left : TimeSpan.FromSeconds(5));
            var answer = await client.SendAsync(new SessionRequest { Op = SessionOps.Ping }, ping.Token).ConfigureAwait(false);
            if (!answer.Ok)
            {
                throw new SessionException(SessionErrors.NoAnswer(answer.Error ?? "ping refused"));
            }

            return client;
        }
        catch (Exception ex) when (ex is OperationCanceledException or IOException or InvalidDataException && !cancellationToken.IsCancellationRequested)
        {
            await client.DisposeAsync().ConfigureAwait(false);
            throw new SessionException(SessionErrors.NoAnswer("no answer to ping"), ex);
        }
        catch
        {
            await client.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    public async Task<SessionResponse> SendAsync(SessionRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var id = Interlocked.Increment(ref _nextId);
        var answer = new TaskCompletionSource<SessionResponse>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[id] = answer;
        try
        {
            if (_closed is { } reason)
            {
                throw new IOException(reason);
            }

            await _write.WaitAsync(cancellationToken).ConfigureAwait(false);
            try
            {
                await SessionProtocol.WriteAsync(_stream, request with { Id = id }, cancellationToken).ConfigureAwait(false);
            }
            finally
            {
                _write.Release();
            }

            using (cancellationToken.Register(() => answer.TrySetCanceled(cancellationToken)))
            {
                return await answer.Task.ConfigureAwait(false);
            }
        }
        finally
        {
            _pending.TryRemove(id, out _);
        }
    }

    /// <summary>Hands every answer to the request with its id; at the end of the stream every open request fails.</summary>
    private async Task ReadLoopAsync()
    {
        var reason = "The session service closed the connection.";
        try
        {
            var reader = new SessionLineReader(_stream);
            while (await reader.ReadLineAsync(_stop.Token).ConfigureAwait(false) is { } line)
            {
                var response = SessionProtocol.Deserialize<SessionResponse>(line) ?? throw new InvalidDataException("Empty answer.");
                if (_pending.TryGetValue(response.Id, out var waiting))
                {
                    waiting.TrySetResult(response);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or JsonException or ObjectDisposedException or OperationCanceledException)
        {
            reason = ex is OperationCanceledException or ObjectDisposedException ? "The connection to the session service was closed." : ex.Message;
        }
        finally
        {
            _closed = reason;
            foreach (var waiting in _pending.Values)
            {
                waiting.TrySetException(new IOException(reason));
            }
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _stop.CancelAsync().ConfigureAwait(false);
        await _stream.DisposeAsync().ConfigureAwait(false);
        await _readLoop.ConfigureAwait(false);
        _stop.Dispose();
        _write.Dispose();
    }
}

/// <summary>
/// Starts <c>snow-mcp.exe service</c> detached. Shell execute on purpose: the service must not inherit the stdio
/// handles of the MCP client, otherwise the client never sees the end of the stream (as in the intranet scraper).
/// </summary>
public sealed class ServiceStarter(string? serverExe = null) : IServiceStarter
{
    /// <summary><c>snow-mcp.exe</c> next to the Manager.</summary>
    public static ServiceStarter NextToApp() => new(Path.Combine(AppContext.BaseDirectory, ProductInfo.ServerExe));

    public void Start()
    {
        var exe = serverExe ?? Environment.ProcessPath ?? throw new InvalidOperationException("Own executable not found.");
        var args = "service";
        if (Path.GetFileNameWithoutExtension(exe).Equals("dotnet", StringComparison.OrdinalIgnoreCase))
        {
            // Started as "dotnet snow-mcp.dll" (tests): start the service the same way.
            args = $"\"{Path.Combine(AppContext.BaseDirectory, "snow-mcp.dll")}\" service";
        }

        var start = new ProcessStartInfo(exe, args)
        {
            UseShellExecute = true,
            WindowStyle = ProcessWindowStyle.Hidden,
            WorkingDirectory = AppContext.BaseDirectory,
        };
        using var process = Process.Start(start);
    }
}
