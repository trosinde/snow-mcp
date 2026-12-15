namespace SnowMcp.Core.Session;

/// <summary>Answers one pipe request (spec session-service); platform-free, the Edge comes in as <see cref="IEdgeHost"/>.</summary>
public sealed class SessionHandler(IEdgeHost edge, Func<SnowSettings> settings, LifecycleTimers timers, ISessionLog log)
{
    public async Task<SessionResponse> HandleAsync(SessionRequest request, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(request);
        switch (request.Op)
        {
            case SessionOps.Ping:
                return new SessionResponse { Id = request.Id, Ok = true };
            case SessionOps.Status:
                return new SessionResponse
                {
                    Id = request.Id,
                    Ok = true,
                    State = edge.State.ToString(),
                    Clients = timers.Clients,
                    Host = settings().Instance?.Host,
                };
            case SessionOps.StopEdge:
                await edge.StopAsync().ConfigureAwait(false);
                timers.EdgeStopped();
                log.Write("stopEdge", null, null, null, TimeSpan.Zero);
                return new SessionResponse { Id = request.Id, Ok = true, State = edge.State.ToString() };
            case SessionOps.ForgetSession:
                return await ForgetAsync(request).ConfigureAwait(false);
            case SessionOps.Call:
                return await CallAsync(request, cancellationToken).ConfigureAwait(false);
            default:
                return SessionResponse.Fail(request.Id, $"Unknown operation '{request.Op}'.");
        }
    }

    private async Task<SessionResponse> ForgetAsync(SessionRequest request)
    {
        try
        {
            await edge.ForgetAsync().ConfigureAwait(false);
            return new SessionResponse { Id = request.Id, Ok = true, State = edge.State.ToString() };
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return SessionResponse.Fail(request.Id, SessionErrors.ForgetFailed(ex.Message));
        }
        catch (SessionException ex)
        {
            return SessionResponse.Fail(request.Id, ex.Message);
        }
        finally
        {
            timers.EdgeStopped();
            log.Write(SessionOps.ForgetSession, null, null, null, TimeSpan.Zero);
        }
    }

    private async Task<SessionResponse> CallAsync(SessionRequest request, CancellationToken cancellationToken)
    {
        var current = settings();
        if (current.PortalUrl is not { } portal)
        {
            return SessionResponse.Fail(request.Id, SessionErrors.NoInstance);
        }

        if (!RequestCheck.IsAllowed(request.Method, request.Path))
        {
            log.Write("call refused", request.Method, request.Path, null, TimeSpan.Zero);
            return SessionResponse.Fail(request.Id, SessionErrors.RefusedRequest);
        }

        var started = DateTimeOffset.UtcNow;
        timers.CallStarted();
        try
        {
            var response = await RenewPolicy.RunAsync(
                ct => edge.EnsureStartedAsync(portal, current.Timing, ct), request.Method!, request.Path!, request.Body,
                current.Timing, cancellationToken).ConfigureAwait(false);
            log.Write("call", request.Method, request.Path, response.Status, DateTimeOffset.UtcNow - started);
            return new SessionResponse
            {
                Id = request.Id,
                Ok = true,
                Status = response.Status,
                ContentType = response.ContentType,
                Body = response.Body,
            };
        }
        catch (Exception ex) when (ex is SessionException or PageGoneException or TimeoutException or IOException)
        {
            log.Write("call failed", request.Method, request.Path, null, DateTimeOffset.UtcNow - started, ex.Message);
            return SessionResponse.Fail(request.Id, ex.Message);
        }
        finally
        {
            timers.CallFinished();
        }
    }
}

/// <summary>Metadata log of the service: operation, method, path without query, status, duration – never values.</summary>
public interface ISessionLog
{
    void Write(string operation, string? method, string? path, int? status, TimeSpan duration, string? detail = null);
}

public sealed class FileSessionLog(string directory, TimeProvider time) : ISessionLog
{
    private readonly Lock _gate = new();

    public void Write(string operation, string? method, string? path, int? status, TimeSpan duration, string? detail = null)
    {
        var now = time.GetUtcNow();
        var pathOnly = path?.Split('?', 2)[0];
        var line = $"{now:O} {operation} {method ?? "-"} {pathOnly ?? "-"} {(status?.ToString(System.Globalization.CultureInfo.InvariantCulture) ?? "-")} {duration.TotalMilliseconds:0}ms" + (string.IsNullOrWhiteSpace(detail) ? "" : " " + detail.ReplaceLineEndings(" "));
        try
        {
            lock (_gate)
            {
                Directory.CreateDirectory(directory);
                File.AppendAllText(Path.Combine(directory, $"service-{now:yyyyMMdd}.log"), line + Environment.NewLine);
            }
        }
        catch (IOException)
        {
            // Logging must never break a call.
        }
        catch (UnauthorizedAccessException)
        {
        }
    }
}
