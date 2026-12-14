using System.Diagnostics;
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
/// service when none listens, and proves it answers a ping within 15 s.
/// </summary>
public sealed class SessionClient : IAsyncDisposable
{
    public static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(15);

    private readonly Stream _stream;
    private readonly SessionLineReader _reader;
    private readonly SemaphoreSlim _gate = new(1, 1);
    private long _nextId;

    private SessionClient(Stream stream)
    {
        _stream = stream;
        _reader = new SessionLineReader(stream);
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
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            var id = Interlocked.Increment(ref _nextId);
            await SessionProtocol.WriteAsync(_stream, request with { Id = id }, cancellationToken).ConfigureAwait(false);
            var line = await _reader.ReadLineAsync(cancellationToken).ConfigureAwait(false)
                ?? throw new IOException("The session service closed the connection.");
            var response = SessionProtocol.Deserialize<SessionResponse>(line) ?? throw new InvalidDataException("Empty answer.");
            return response.Id == id ? response : throw new InvalidDataException("Answer to another request.");
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await _stream.DisposeAsync().ConfigureAwait(false);
        _gate.Dispose();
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
