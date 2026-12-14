namespace SnowMcp.Core.Session;

/// <summary>Messages of the session service, quoted exactly in the spec session-service.</summary>
public static class SessionErrors
{
    public const string NoInstance =
        @"No ServiceNow instance configured. Set instanceUrl in %APPDATA%\SnowMcp\settings.json.";

    public const string RefusedRequest = "Only GET and POST below /api/ on the configured instance are allowed.";

    public const string EdgeNotFound = "Microsoft Edge not found";

    public static string SignInTimeout(string host) => $"Sign-in to {host} did not finish within 2 minutes.";

    public static string NoAnswer(string cause) => $"Snow MCP session service did not answer within 15 s: {cause}";

    public static string Connected(string host) => $"Connected to {host}.";

    public static string ForgetFailed(string cause) => $"Edge session could not be removed: {cause}";
}

/// <summary>A failure whose message may be shown to the user and the assistant as it is.</summary>
public sealed class SessionException : Exception
{
    public SessionException(string message)
        : base(message)
    {
    }

    public SessionException(string message, Exception inner)
        : base(message, inner)
    {
    }

    public SessionException()
    {
    }
}
