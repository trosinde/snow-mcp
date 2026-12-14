namespace SnowMcp.Core.Session;

/// <summary>Answer of the session service to a status request.</summary>
/// <param name="State"><see cref="EdgeState"/> name.</param>
/// <param name="Clients">Connected clients, the asking one included.</param>
/// <param name="Host">Host of the configured instance, or null.</param>
public sealed record SessionStatus(string State, int Clients, string? Host);

/// <summary>Status and control of the session service for the Manager (design D4 of add-connection-page).</summary>
public interface ISessionControl
{
    /// <summary>The service's status, or null when no service answers. Never starts the service.</summary>
    Task<SessionStatus?> StatusAsync(CancellationToken cancellationToken);

    /// <summary>Closes Edge at once; starts the service when needed.</summary>
    /// <exception cref="SessionException">With the service's error text.</exception>
    Task StopEdgeAsync(CancellationToken cancellationToken);

    /// <summary>Closes Edge and deletes the service's Edge profile; starts the service when needed.</summary>
    /// <exception cref="SessionException">With the service's error text.</exception>
    Task ForgetSessionAsync(CancellationToken cancellationToken);
}
