using System.Collections.Concurrent;
using SnowMcp.Core.Approval;
using SnowMcp.Core.Session;

namespace SnowMcp.Manager.Core.Approval;

/// <summary>
/// Manager side of the approval pipe (design D8): accepts several servers, keeps their open requests and sends the
/// user's answer back to the server that asked. A lost connection closes its requests.
/// </summary>
public sealed class ApprovalHost(IStreamAcceptor acceptor) : IAsyncDisposable
{
    private readonly CancellationTokenSource _stop = new();
    private readonly ConcurrentDictionary<string, (ApprovalRequest Request, Connection Connection)> _pending = new(StringComparer.Ordinal);
    private readonly ConcurrentDictionary<Connection, byte> _connections = new();
    private Task? _accept;
    private int _disposed;

    /// <summary>A new request to show; raised on a pool thread.</summary>
    public event EventHandler<ApprovalRequest>? Requested;

    /// <summary>A request ended without the user (cancel, timeout on the server, lost connection).</summary>
    public event EventHandler<string>? Closed;

    /// <summary>A second Manager start asks to show the main window.</summary>
    public event EventHandler? ShowRequested;

    public IReadOnlyList<ApprovalRequest> Pending => _pending.Values.Select(p => p.Request).OrderBy(r => r.CreatedAt).ToList();

    public void Start() => _accept ??= Task.Run(AcceptLoopAsync);

    /// <summary>Sends the user's answer; false when the request is no longer open.</summary>
    public async Task<bool> AnswerAsync(string requestId, bool approved)
    {
        if (!_pending.TryRemove(requestId, out var p))
        {
            return false;
        }

        return await p.Connection.SendAsync(new ApprovalMessage { Type = ApprovalMessageTypes.ApproveResponse, RequestId = requestId, Approved = approved })
            .ConfigureAwait(false);
    }

    /// <summary>Denies every open request (Exit).</summary>
    public async Task DenyAllAsync()
    {
        foreach (var id in _pending.Keys.ToList())
        {
            await AnswerAsync(id, approved: false).ConfigureAwait(false);
        }
    }

    private async Task AcceptLoopAsync()
    {
        while (!_stop.IsCancellationRequested)
        {
            Stream stream;
            try
            {
                stream = await acceptor.AcceptAsync(_stop.Token).ConfigureAwait(false);
            }
            catch (OperationCanceledException)
            {
                return;
            }
            catch (IOException)
            {
                await Task.Delay(200).ConfigureAwait(false);
                continue;
            }

            var connection = new Connection(stream);
            _connections[connection] = 0;
            _ = Task.Run(() => ServeAsync(connection));
        }
    }

    private async Task ServeAsync(Connection connection)
    {
        try
        {
            var reader = new SessionLineReader(connection.Stream);
            while (await reader.ReadLineAsync(_stop.Token).ConfigureAwait(false) is { } line)
            {
                var message = SessionProtocol.Deserialize<ApprovalMessage>(line);
                switch (message)
                {
                    case { Type: ApprovalMessageTypes.Register }:
                        connection.Client = message.Client;
                        break;
                    case { Type: ApprovalMessageTypes.ApproveRequest, Request: { } request }:
                        var named = string.IsNullOrWhiteSpace(request.Client) ? request with { Client = connection.Client ?? "An assistant" } : request;
                        _pending[named.RequestId] = (named, connection);
                        Requested?.Invoke(this, named);
                        break;
                    case { Type: ApprovalMessageTypes.ApproveCancel, RequestId: { } id }:
                        if (_pending.TryRemove(id, out _))
                        {
                            Closed?.Invoke(this, id);
                        }

                        break;
                    case { Type: ApprovalMessageTypes.Show }:
                        ShowRequested?.Invoke(this, EventArgs.Empty);
                        break;
                }
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or OperationCanceledException or ObjectDisposedException or System.Text.Json.JsonException)
        {
        }
        finally
        {
            _connections.TryRemove(connection, out _);
            foreach (var (id, p) in _pending.ToList())
            {
                if (p.Connection == connection && _pending.TryRemove(id, out _))
                {
                    Closed?.Invoke(this, id);
                }
            }

            await connection.DisposeAsync().ConfigureAwait(false);
        }
    }

    public async ValueTask DisposeAsync()
    {
        if (Interlocked.Exchange(ref _disposed, 1) == 1)
        {
            return;
        }

        await _stop.CancelAsync().ConfigureAwait(false);
        foreach (var c in _connections.Keys)
        {
            await c.DisposeAsync().ConfigureAwait(false);
        }

        if (_accept is not null)
        {
            await _accept.ConfigureAwait(false);
        }

        _stop.Dispose();
    }

    private sealed class Connection(Stream stream) : IAsyncDisposable
    {
        private readonly SemaphoreSlim _write = new(1, 1);
        private int _disposed;

        public Stream Stream => stream;

        public string? Client { get; set; }

        public async Task<bool> SendAsync(ApprovalMessage message)
        {
            try
            {
                await _write.WaitAsync().ConfigureAwait(false);
                try
                {
                    await SessionProtocol.WriteAsync(stream, message, CancellationToken.None).ConfigureAwait(false);
                    return true;
                }
                finally
                {
                    _write.Release();
                }
            }
            catch (Exception ex) when (ex is IOException or ObjectDisposedException)
            {
                return false;
            }
        }

        public async ValueTask DisposeAsync()
        {
            if (Interlocked.Exchange(ref _disposed, 1) == 0)
            {
                await stream.DisposeAsync().ConfigureAwait(false);
            }
        }
    }
}

/// <summary>Sends <c>show</c> to a running Manager (second start, design D9).</summary>
public static class ManagerShow
{
    public static async Task<bool> SendAsync(IPipeConnector connector, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(connector);
        var stream = await connector.TryConnectAsync(TimeSpan.FromSeconds(2), cancellationToken).ConfigureAwait(false);
        if (stream is null)
        {
            return false;
        }

        await using (stream.ConfigureAwait(false))
        {
            await SessionProtocol.WriteAsync(stream, new ApprovalMessage { Type = ApprovalMessageTypes.Show }, cancellationToken).ConfigureAwait(false);
            return true;
        }
    }
}
