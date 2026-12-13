namespace SnowMcp.Core.Session;

/// <summary>
/// Idle close of Edge (no call for <see cref="SessionTiming.Idle"/>) and exit of the service (no client for
/// <see cref="SessionTiming.LastClient"/>), on a <see cref="TimeProvider"/> so tests control the time.
/// </summary>
public sealed class LifecycleTimers : IDisposable
{
    private readonly Lock _gate = new();
    private readonly ITimer _idle;
    private readonly ITimer _lastClient;
    private int _clients;
    private int _runningCalls;
    private Func<SessionTiming> _timing;

    public LifecycleTimers(TimeProvider time, Func<SessionTiming> timing, Action idle, Action lastClientGone)
    {
        _timing = timing;
        _idle = time.CreateTimer(_ => idle(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        _lastClient = time.CreateTimer(_ => lastClientGone(), null, Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        // Started without a client: exit if nobody connects.
        _lastClient.Change(_timing().LastClient, Timeout.InfiniteTimeSpan);
    }

    public int Clients
    {
        get
        {
            lock (_gate)
            {
                return _clients;
            }
        }
    }

    public void ClientConnected()
    {
        lock (_gate)
        {
            _clients++;
            _lastClient.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        }
    }

    public void ClientDisconnected()
    {
        lock (_gate)
        {
            _clients = Math.Max(0, _clients - 1);
            if (_clients == 0)
            {
                _lastClient.Change(_timing().LastClient, Timeout.InfiniteTimeSpan);
            }
        }
    }

    public void CallStarted()
    {
        lock (_gate)
        {
            _runningCalls++;
            _idle.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        }
    }

    public void CallFinished()
    {
        lock (_gate)
        {
            _runningCalls = Math.Max(0, _runningCalls - 1);
            if (_runningCalls == 0)
            {
                _idle.Change(_timing().Idle, Timeout.InfiniteTimeSpan);
            }
        }
    }

    /// <summary>Edge was stopped by hand: no idle close pending.</summary>
    public void EdgeStopped()
    {
        lock (_gate)
        {
            _idle.Change(Timeout.InfiniteTimeSpan, Timeout.InfiniteTimeSpan);
        }
    }

    public void Dispose()
    {
        _idle.Dispose();
        _lastClient.Dispose();
    }
}
