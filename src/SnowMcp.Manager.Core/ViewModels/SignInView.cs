using System.Globalization;
using SnowMcp.Core.Session;
using SnowMcp.Manager.Core.Platform;

namespace SnowMcp.Manager.Core.ViewModels;

/// <summary>Pill and the rows <c>Edge</c> and <c>Service</c> of the card Sign-in (spec connection-page, design D8).</summary>
public sealed record SignInView(Pill Pill, string Edge, string Service)
{
    public const string SignedIn = "Signed in";
    public const string Waiting = "Waiting for confirmation";
    public const string EdgeClosed = "Edge closed";
    public const string EdgeNotFound = "Edge not found";
    public const string NotRunning = "Not running";
    public const string NotConfigured = "Not configured";

    public const string EdgeRunningText = "Running hidden · closes after 10 min without calls";
    public const string EdgeIdleText = "Closed · starts on the next call";
    public const string EdgeSigningInText = "Window shown for the sign-in confirmation";
    public const string EdgeUnavailableText = SessionErrors.EdgeNotFound;
    public const string NoServiceEdgeText = "–";
    public const string NoServiceText = "Not running · starts with the first call";

    /// <param name="status">The service's status, or null when no service answers.</param>
    /// <param name="hasInstance">An instance is configured.</param>
    public static SignInView From(SessionStatus? status, bool hasInstance)
    {
        if (status is null)
        {
            return new SignInView(hasInstance ? new Pill(NotRunning, null) : new Pill(NotConfigured, StatusLevel.Warning), NoServiceEdgeText, NoServiceText);
        }

        var (pill, edge) = status.State switch
        {
            nameof(EdgeState.Running) => (new Pill(SignedIn, StatusLevel.Ok), EdgeRunningText),
            nameof(EdgeState.SigningIn) => (new Pill(Waiting, StatusLevel.Warning), EdgeSigningInText),
            nameof(EdgeState.Unavailable) => (new Pill(EdgeNotFound, StatusLevel.Error), EdgeUnavailableText),
            _ => (new Pill(EdgeClosed, null), EdgeIdleText),
        };
        return new SignInView(hasInstance ? pill : new Pill(NotConfigured, StatusLevel.Warning), edge, ServiceText(status));
    }

    private static string ServiceText(SessionStatus status)
    {
        var connections = status.Clients == 1 ? "1 connection" : string.Create(CultureInfo.InvariantCulture, $"{status.Clients} connections");
        return status.Host is { Length: > 0 } host ? $"Running for {host} · {connections}" : $"Running · {connections}";
    }
}
