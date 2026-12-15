using SnowMcp.Core.Session;

namespace SnowMcp.Tests;

/// <summary>In-memory Edge: answers come from <see cref="FakePage.Answers"/>, one per call.</summary>
internal sealed class FakeEdgeHost : IEdgeHost
{
    public static SnowSettings Settings { get; } = new(new Uri("https://snow.example.local/"), "sp", SessionTiming.Default);

    public FakePage Page { get; } = new();

    public int Starts { get; private set; }

    public int Stops { get; private set; }

    public int Forgets { get; private set; }

    /// <summary>Thrown by the next <see cref="ForgetAsync"/>, as a locked profile folder would.</summary>
    public Exception? ForgetFailure { get; set; }

    public EdgeState State { get; private set; } = EdgeState.Idle;

    public Task<IInstancePage> EnsureStartedAsync(Uri portalUrl, SessionTiming timing, CancellationToken cancellationToken)
    {
        if (State != EdgeState.Running)
        {
            Starts++;
            State = EdgeState.Running;
        }

        return Task.FromResult<IInstancePage>(Page);
    }

    public Task StopAsync()
    {
        Stops++;
        State = EdgeState.Idle;
        return Task.CompletedTask;
    }

    public Task ForgetAsync()
    {
        Forgets++;
        State = EdgeState.Idle;
        return ForgetFailure is { } e ? Task.FromException(e) : Task.CompletedTask;
    }

    internal sealed class FakePage : IInstancePage
    {
        public Queue<Func<PageResponse>> Answers { get; } = new();

        public int Calls { get; private set; }

        public int Reloads { get; private set; }

        public Task<PageResponse> FetchAsync(string method, string path, string? body, CancellationToken cancellationToken)
        {
            Calls++;
            return Task.FromResult(Answers.Count > 0 ? Answers.Dequeue()() : Ok);
        }

        public Task ReloadAsync(SessionTiming timing, CancellationToken cancellationToken)
        {
            Reloads++;
            return Task.CompletedTask;
        }

        public static PageResponse Ok { get; } = new(200, "application/json", """{"result":{}}""");
    }
}

internal sealed class ListLog : ISessionLog
{
    public List<string> Lines { get; } = [];

    public void Write(string operation, string? method, string? path, int? status, TimeSpan duration, string? detail = null) =>
        Lines.Add($"{operation} {method} {path} {status}");
}
