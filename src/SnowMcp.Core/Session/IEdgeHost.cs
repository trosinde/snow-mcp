namespace SnowMcp.Core.Session;

public enum EdgeState
{
    /// <summary>Not started or closed (idle, stop); starts on the next call.</summary>
    Idle,
    Running,

    /// <summary>The Edge window is shown for a sign-in confirmation; calls wait.</summary>
    SigningIn,

    /// <summary>Edge cannot be started, e.g. not installed.</summary>
    Unavailable,
}

/// <summary>Response of a <c>fetch</c> inside the instance page; never contains the token.</summary>
/// <param name="Status">HTTP status; 0 for a redirect that <c>redirect: 'manual'</c> stopped.</param>
public sealed record PageResponse(int Status, string ContentType, string Body);

/// <summary>The one Edge of the service (implemented in <c>SnowMcp.Core.Edge</c>, faked in tests).</summary>
public interface IEdgeHost
{
    EdgeState State { get; }

    /// <summary>Starts Edge if needed, opens <paramref name="portalUrl"/> and waits until the user is signed in.</summary>
    Task<IInstancePage> EnsureStartedAsync(Uri portalUrl, SessionTiming timing, CancellationToken cancellationToken);

    /// <summary>Closes Edge; no Edge process of the service is left afterwards.</summary>
    Task StopAsync();

    /// <summary>
    /// Closes Edge and deletes its profile folder; no call starts Edge before this is done.
    /// Throws <see cref="IOException"/>, <see cref="UnauthorizedAccessException"/> or <see cref="SessionException"/>
    /// when the folder cannot be removed.
    /// </summary>
    Task ForgetAsync();
}

public interface IInstancePage
{
    /// <exception cref="PageGoneException">The page navigated away or was closed during the call.</exception>
    Task<PageResponse> FetchAsync(string method, string path, string? body, CancellationToken cancellationToken);

    /// <summary>Reloads the instance page and waits until the user is signed in again.</summary>
    Task ReloadAsync(SessionTiming timing, CancellationToken cancellationToken);
}

/// <summary>The call could not run because the page changed under it (for example an SSO redirect).</summary>
public sealed class PageGoneException : Exception
{
    public PageGoneException(string message)
        : base(message)
    {
    }

    public PageGoneException(string message, Exception inner)
        : base(message, inner)
    {
    }

    public PageGoneException()
    {
    }
}
