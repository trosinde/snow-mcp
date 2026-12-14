using System.Text.Json;

namespace SnowMcp.Core.Session;

/// <summary>
/// Settings the session service needs, read from <c>settings.json</c> on every call (design D9).
/// <see cref="Timing"/> holds the fixed product times; the <c>testing</c> section of the file may shorten them and
/// allow <c>http</c> on loopback, which only automated tests use.
/// </summary>
public sealed record SnowSettings(Uri? Instance, string PortalPath, SessionTiming Timing)
{
    public static SnowSettings Empty { get; } = new(null, "sp", SessionTiming.Default);

    /// <summary>Instance page Edge opens, e.g. <c>https://snow.example.local/sp</c>.</summary>
    public Uri? PortalUrl => Instance is null ? null : new Uri(Instance, PortalPath);

    /// <summary><c>testing.allowLoopbackHttp</c>: <c>http</c> on loopback is accepted (automated tests only).</summary>
    public bool AllowLoopbackHttp { get; init; }

    public static SnowSettings Load(string path)
    {
        if (!File.Exists(path))
        {
            return Empty;
        }

        JsonDocument doc;
        try
        {
            doc = JsonDocument.Parse(File.ReadAllText(path), new JsonDocumentOptions { CommentHandling = JsonCommentHandling.Skip, AllowTrailingCommas = true });
        }
        catch (JsonException)
        {
            return Empty;
        }

        using (doc)
        {
            return Parse(doc.RootElement);
        }
    }

    internal static SnowSettings Parse(JsonElement root)
    {
        if (root.ValueKind != JsonValueKind.Object)
        {
            return Empty;
        }

        var testing = root.TryGetProperty("testing", out var t) && t.ValueKind == JsonValueKind.Object ? t : default;
        var allowLoopbackHttp = testing.ValueKind == JsonValueKind.Object
            && testing.TryGetProperty("allowLoopbackHttp", out var a) && a.ValueKind == JsonValueKind.True;

        var portal = root.TryGetProperty("portalPath", out var p) && p.ValueKind == JsonValueKind.String
            && IsPortalPath(p.GetString()!) ? p.GetString()! : "sp";

        Uri? instance = null;
        if (root.TryGetProperty("instanceUrl", out var u) && u.ValueKind == JsonValueKind.String)
        {
            instance = ParseInstance(u.GetString()!, allowLoopbackHttp);
        }

        return new SnowSettings(instance, portal, SessionTiming.Default.With(testing)) { AllowLoopbackHttp = allowLoopbackHttp };
    }

    /// <summary>Only <c>https://host[:port]</c> without path, query or user info; <c>http</c> on loopback only in tests.</summary>
    public static Uri? ParseInstance(string text, bool allowLoopbackHttp)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (!Uri.TryCreate(text.Trim(), UriKind.Absolute, out var uri))
        {
            return null;
        }

        var schemeOk = uri.Scheme == Uri.UriSchemeHttps || (allowLoopbackHttp && uri.Scheme == Uri.UriSchemeHttp && uri.IsLoopback);
        if (!schemeOk || uri.AbsolutePath != "/" || uri.Query.Length > 0 || uri.Fragment.Length > 0 || uri.UserInfo.Length > 0)
        {
            return null;
        }

        return new Uri(uri.GetLeftPart(UriPartial.Authority) + "/");
    }

    /// <summary>1 to 40 letters, digits, <c>-</c> or <c>_</c>.</summary>
    public static bool IsPortalPath(string value) =>
        value is not null && value.Length is > 0 and <= 40 && value.All(c => char.IsAsciiLetterOrDigit(c) || c is '_' or '-');
}

/// <summary>Times of the session service (spec session-service).</summary>
public sealed record SessionTiming(TimeSpan SilentSignIn, TimeSpan SignInTimeout, TimeSpan Idle, TimeSpan LastClient)
{
    public static SessionTiming Default { get; } = new(TimeSpan.FromSeconds(30), TimeSpan.FromMinutes(2), TimeSpan.FromMinutes(10), TimeSpan.FromSeconds(30));

    /// <summary>How long an approval window waits (spec order-approval); <c>testing.approvalSeconds</c> shortens it.</summary>
    public TimeSpan Approval { get; init; } = TimeSpan.FromMinutes(2);

    internal SessionTiming With(JsonElement testing)
    {
        if (testing.ValueKind != JsonValueKind.Object)
        {
            return this;
        }

        return new SessionTiming(
            Seconds(testing, "signInGraceSeconds") ?? SilentSignIn,
            Seconds(testing, "signInTimeoutSeconds") ?? SignInTimeout,
            Seconds(testing, "idleSeconds") ?? Idle,
            Seconds(testing, "lastClientSeconds") ?? LastClient)
        {
            Approval = Seconds(testing, "approvalSeconds") ?? Approval,
        };
    }

    private static TimeSpan? Seconds(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetDouble(out var d) && d > 0 && d <= 3600
            ? TimeSpan.FromSeconds(d)
            : null;
}
