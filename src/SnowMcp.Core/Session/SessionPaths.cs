namespace SnowMcp.Core.Session;

/// <summary>ServiceNow paths the session checks use (<c>snow-mcp.exe check</c> and the Manager's connection test).</summary>
public static class SessionPaths
{
    /// <summary>The signed-in user; answers 200 only with a valid session.</summary>
    public const string CurrentUser = "/api/now/ui/user/current_user";
}
