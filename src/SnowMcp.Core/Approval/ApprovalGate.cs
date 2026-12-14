using System.Collections.Concurrent;
using SnowMcp.Core.Session;

namespace SnowMcp.Core.Approval;

/// <summary>What the order path needs from the Manager.</summary>
public interface IApprovalGate
{
    TimeSpan Timeout { get; }

    Task<ApprovalOutcome> RequestAsync(ApprovalRequest request, CancellationToken cancellationToken);
}

/// <summary>
/// Server side of the Manager pipe (design D7): connects on the first request, never starts the Manager, registers
/// once per connection and waits for the answer until the request expires.
/// </summary>
public sealed class ApprovalGate(IPipeConnector connector, TimeSpan timeout, TimeProvider? time = null, string version = "") : IApprovalGate, IAsyncDisposable
{
    private readonly TimeProvider _time = time ?? TimeProvider.System;
    private readonly SemaphoreSlim _connect = new(1, 1);
    private readonly SemaphoreSlim _write = new(1, 1);
    private readonly ConcurrentDictionary<string, TaskCompletionSource<ApprovalOutcome>> _pending = new(StringComparer.Ordinal);
    private Stream? _stream;
    private string _client = "";

    public TimeSpan Timeout => timeout;

    /// <summary>Name of the MCP client, sent with <c>register</c>.</summary>
    public void SetClient(string? client) => _client = client ?? "";

    public async Task<ApprovalOutcome> RequestAsync(ApprovalRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        var now = _time.GetUtcNow();
        request = request with { CreatedAt = now, ExpiresAt = now + timeout };
        var stream = await ConnectAsync(cancellationToken).ConfigureAwait(false);
        if (stream is null)
        {
            return ApprovalOutcome.ManagerUnavailable;
        }

        var answer = new TaskCompletionSource<ApprovalOutcome>(TaskCreationOptions.RunContinuationsAsynchronously);
        _pending[request.RequestId] = answer;
        try
        {
            if (!await SendAsync(new ApprovalMessage { Type = ApprovalMessageTypes.ApproveRequest, Request = request }, cancellationToken).ConfigureAwait(false))
            {
                return ApprovalOutcome.ManagerUnavailable;
            }

            var expired = Task.Delay(timeout, _time, cancellationToken);
            var first = await Task.WhenAny(answer.Task, expired).ConfigureAwait(false);
            if (first == answer.Task)
            {
                return await answer.Task.ConfigureAwait(false);
            }

            await SendAsync(new ApprovalMessage { Type = ApprovalMessageTypes.ApproveCancel, RequestId = request.RequestId }, CancellationToken.None).ConfigureAwait(false);
            cancellationToken.ThrowIfCancellationRequested();
            return ApprovalOutcome.TimedOut;
        }
        finally
        {
            _pending.TryRemove(request.RequestId, out _);
        }
    }

    private async Task<Stream?> ConnectAsync(CancellationToken cancellationToken)
    {
        await _connect.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_stream is not null)
            {
                return _stream;
            }

            var stream = await connector.TryConnectAsync(TimeSpan.FromSeconds(1), cancellationToken).ConfigureAwait(false);
            if (stream is null)
            {
                return null;
            }

            _stream = stream;
            _ = Task.Run(() => ReadLoopAsync(stream), CancellationToken.None);
            var registered = await SendAsync(new ApprovalMessage
            {
                Type = ApprovalMessageTypes.Register,
                Client = _client,
                ProcessId = Environment.ProcessId,
                Version = version,
            }, cancellationToken).ConfigureAwait(false);
            return registered ? stream : null;
        }
        finally
        {
            _connect.Release();
        }
    }

    private async Task ReadLoopAsync(Stream stream)
    {
        try
        {
            var reader = new SessionLineReader(stream);
            while (await reader.ReadLineAsync(CancellationToken.None).ConfigureAwait(false) is { } line)
            {
                var message = SessionProtocol.Deserialize<ApprovalMessage>(line);
                if (message is { Type: ApprovalMessageTypes.ApproveResponse, RequestId: { } id } && _pending.TryGetValue(id, out var tcs))
                {
                    tcs.TrySetResult(message.Approved == true ? ApprovalOutcome.Approved : ApprovalOutcome.Denied);
                }
            }
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or ObjectDisposedException or InvalidOperationException or System.Text.Json.JsonException)
        {
        }

        // Pipe gone: open requests cannot be answered any more.
        await DropAsync(stream).ConfigureAwait(false);
        foreach (var tcs in _pending.Values)
        {
            tcs.TrySetResult(ApprovalOutcome.ManagerUnavailable);
        }
    }

    private async Task<bool> SendAsync(ApprovalMessage message, CancellationToken cancellationToken)
    {
        var stream = _stream;
        if (stream is null)
        {
            return false;
        }

        await _write.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            await SessionProtocol.WriteAsync(stream, message, cancellationToken).ConfigureAwait(false);
            return true;
        }
        catch (Exception ex) when (ex is IOException or ObjectDisposedException)
        {
            await DropAsync(stream).ConfigureAwait(false);
            return false;
        }
        finally
        {
            _write.Release();
        }
    }

    private async Task DropAsync(Stream stream)
    {
        if (Interlocked.CompareExchange(ref _stream, null, stream) == stream)
        {
            await stream.DisposeAsync().ConfigureAwait(false);
        }
    }

    public async ValueTask DisposeAsync()
    {
        foreach (var (id, tcs) in _pending)
        {
            await SendAsync(new ApprovalMessage { Type = ApprovalMessageTypes.ApproveCancel, RequestId = id }, CancellationToken.None).ConfigureAwait(false);
            // A cancelled request never counts as approved.
            tcs.TrySetResult(ApprovalOutcome.Denied);
        }

        if (_stream is { } s)
        {
            await DropAsync(s).ConfigureAwait(false);
        }

        _connect.Dispose();
        _write.Dispose();
    }
}
