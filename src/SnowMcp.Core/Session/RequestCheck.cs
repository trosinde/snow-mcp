namespace SnowMcp.Core.Session;

/// <summary>Only GET and POST on relative paths below <c>/api/</c> of the configured instance (spec session-service).</summary>
public static class RequestCheck
{
    public static bool IsAllowed(string? method, string? path)
    {
        if (method is not ("GET" or "POST") || string.IsNullOrEmpty(path) || path.Length > 4096)
        {
            return false;
        }

        if (!path.StartsWith("/api/", StringComparison.Ordinal) || path.Contains("://", StringComparison.Ordinal))
        {
            return false;
        }

        var pathPart = path.Split('?', 2)[0];
        if (pathPart.Contains("..", StringComparison.Ordinal) || pathPart.Contains("//", StringComparison.Ordinal)
            || pathPart.Contains('\\', StringComparison.Ordinal) || pathPart.Contains('%', StringComparison.Ordinal))
        {
            return false;
        }

        return !path.Any(c => char.IsControl(c) || char.IsWhiteSpace(c) || c == '#');
    }
}
