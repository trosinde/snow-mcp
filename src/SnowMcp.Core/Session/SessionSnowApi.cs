using SnowMcp.Core.Catalog;

namespace SnowMcp.Core.Session;

/// <summary>
/// <see cref="ISnowApi"/> over the session pipe (design D2): connects on the first call, keeps the connection for the
/// life of the MCP server and reconnects once when the pipe broke (for example after the service restarted).
/// The Manager also uses it as <see cref="ISessionControl"/> on the same connection (design D4 of add-connection-page).
/// </summary>
public sealed class SessionSnowApi(IPipeConnector connector, IServiceStarter starter, TimeProvider time) : ISnowApi, ISessionControl, IAsyncDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private SessionClient? _client;

    public async Task<SnowApiResponse> GetAsync(string pathAndQuery, CancellationToken cancellationToken)
    {
        var request = new SessionRequest { Op = SessionOps.Call, Method = "GET", Path = pathAndQuery };
        SessionResponse response;
        try
        {
            response = await SendAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or ObjectDisposedException)
        {
            await DropAsync().ConfigureAwait(false);
            try
            {
                response = await SendAsync(request, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception again) when (again is IOException or InvalidDataException or ObjectDisposedException)
            {
                await DropAsync().ConfigureAwait(false);
                throw new SessionException(SessionErrors.NoAnswer(again.Message), again);
            }
        }

        if (!response.Ok)
        {
            throw new SessionException(response.Error ?? SessionErrors.NoAnswer("empty error"));
        }

        return new SnowApiResponse(response.Status ?? 0, response.ContentType, response.Body ?? "");
    }

    public async Task<SnowApiResponse> PostAsync(string path, string jsonBody, CancellationToken cancellationToken)
    {
        // Make sure the connection is alive before anything is sent: only then may we reconnect.
        try
        {
            await SendAsync(new SessionRequest { Op = SessionOps.Ping }, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or ObjectDisposedException)
        {
            await DropAsync().ConfigureAwait(false);
            try
            {
                await SendAsync(new SessionRequest { Op = SessionOps.Ping }, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception again) when (again is IOException or InvalidDataException or ObjectDisposedException)
            {
                await DropAsync().ConfigureAwait(false);
                throw new SessionException(SessionErrors.NoAnswer(again.Message), again);
            }
        }

        SessionResponse response;
        try
        {
            response = await SendAsync(new SessionRequest { Op = SessionOps.Call, Method = "POST", Path = path, Body = jsonBody }, cancellationToken)
                .ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or ObjectDisposedException or OperationCanceledException)
        {
            // Sent or maybe sent: never repeat.
            await DropAsync().ConfigureAwait(false);
            throw new OrderOutcomeUnknownException(ex.Message, ex);
        }

        if (!response.Ok)
        {
            throw new SessionException(response.Error ?? SessionErrors.NoAnswer("empty error"));
        }

        return new SnowApiResponse(response.Status ?? 0, response.ContentType, response.Body ?? "");
    }

    public async Task<SessionStatus?> StatusAsync(CancellationToken cancellationToken)
    {
        SessionClient? client;
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_client is null)
            {
                try
                {
                    _client = await SessionClient.TryConnectRunningAsync(connector, time, cancellationToken).ConfigureAwait(false);
                }
                catch (SessionException)
                {
                    return null;
                }
            }

            client = _client;
        }
        finally
        {
            _gate.Release();
        }

        if (client is null)
        {
            return null;
        }

        try
        {
            var response = await client.SendAsync(new SessionRequest { Op = SessionOps.Status }, cancellationToken).ConfigureAwait(false);
            return response.Ok ? new SessionStatus(response.State ?? "", response.Clients ?? 0, response.Host) : null;
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or ObjectDisposedException)
        {
            await DropAsync().ConfigureAwait(false);
            return null;
        }
    }

    public Task StopEdgeAsync(CancellationToken cancellationToken) => ControlAsync(SessionOps.StopEdge, cancellationToken);

    public Task ForgetSessionAsync(CancellationToken cancellationToken) => ControlAsync(SessionOps.ForgetSession, cancellationToken);

    /// <summary>Stop and forget may be repeated, so a broken connection is reopened once.</summary>
    private async Task ControlAsync(string op, CancellationToken cancellationToken)
    {
        var request = new SessionRequest { Op = op };
        SessionResponse response;
        try
        {
            response = await SendAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (Exception ex) when (ex is IOException or InvalidDataException or ObjectDisposedException)
        {
            await DropAsync().ConfigureAwait(false);
            try
            {
                response = await SendAsync(request, cancellationToken).ConfigureAwait(false);
            }
            catch (Exception again) when (again is IOException or InvalidDataException or ObjectDisposedException)
            {
                await DropAsync().ConfigureAwait(false);
                throw new SessionException(SessionErrors.NoAnswer(again.Message), again);
            }
        }

        if (!response.Ok)
        {
            throw new SessionException(response.Error ?? SessionErrors.NoAnswer("empty error"));
        }
    }

    private async Task<SessionResponse> SendAsync(SessionRequest request, CancellationToken cancellationToken)
    {
        SessionClient client;
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            _client ??= await SessionClient.ConnectAsync(connector, starter, time, cancellationToken).ConfigureAwait(false);
            client = _client;
        }
        finally
        {
            _gate.Release();
        }

        return await client.SendAsync(request, cancellationToken).ConfigureAwait(false);
    }

    private async Task DropAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            if (_client is not null)
            {
                await _client.DisposeAsync().ConfigureAwait(false);
                _client = null;
            }
        }
        finally
        {
            _gate.Release();
        }
    }

    public async ValueTask DisposeAsync()
    {
        await DropAsync().ConfigureAwait(false);
        _gate.Dispose();
    }
}
