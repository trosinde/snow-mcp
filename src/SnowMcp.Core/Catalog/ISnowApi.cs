namespace SnowMcp.Core.Catalog;

/// <summary>Answer of one ServiceNow call as the session service returns it; never carries a cookie or token.</summary>
public sealed record SnowApiResponse(int Status, string? ContentType, string Body);

/// <summary>
/// Read access to the ServiceNow REST API (design D2). The server implements it over the session pipe; tests use a
/// fake. Failures the user may see (no instance, sign-in timeout, service down) come as
/// <see cref="Session.SessionException"/> with the service's text.
/// </summary>
public interface ISnowApi
{
    /// <param name="pathAndQuery">Path below <c>/api/</c> with an already encoded query.</param>
    Task<SnowApiResponse> GetAsync(string pathAndQuery, CancellationToken cancellationToken);

    /// <summary>
    /// One POST with a JSON body, never repeated (design D1 of add-ordering-and-requests). Throws
    /// <see cref="OrderOutcomeUnknownException"/> when the answer was lost after the request was sent.
    /// </summary>
    Task<SnowApiResponse> PostAsync(string path, string jsonBody, CancellationToken cancellationToken);
}

/// <summary>The POST was sent, but its answer was lost: it may have taken effect.</summary>
public sealed class OrderOutcomeUnknownException : Exception
{
    public OrderOutcomeUnknownException()
    {
    }

    public OrderOutcomeUnknownException(string message)
        : base(message)
    {
    }

    public OrderOutcomeUnknownException(string message, Exception inner)
        : base(message, inner)
    {
    }
}
