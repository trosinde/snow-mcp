namespace SnowMcp.Core.Session;

/// <summary>When an answer means "session expired" (spec: 401, redirect to a sign-in page, HTML instead of JSON).</summary>
public static class RenewPolicy
{
    public static bool NeedsRenew(PageResponse response) =>
        response.Status == 401
        || response.Status == 0
        || response.Status is >= 300 and < 400
        || response.ContentType.StartsWith("text/html", StringComparison.OrdinalIgnoreCase);

    /// <summary>Runs the call, and once more after one reload if the first answer needs a renewal.</summary>
    public static async Task<PageResponse> RunAsync(
        Func<CancellationToken, Task<IInstancePage>> page, string method, string path, string? body,
        SessionTiming timing, CancellationToken cancellationToken)
    {
        var current = await page(cancellationToken).ConfigureAwait(false);
        try
        {
            var first = await current.FetchAsync(method, path, body, cancellationToken).ConfigureAwait(false);
            if (!NeedsRenew(first))
            {
                return first;
            }
        }
        catch (PageGoneException)
        {
            // The page changed under the call (SSO redirect): same as an expired session.
        }

        current = await page(cancellationToken).ConfigureAwait(false);
        await current.ReloadAsync(timing, cancellationToken).ConfigureAwait(false);
        return await current.FetchAsync(method, path, body, cancellationToken).ConfigureAwait(false);
    }
}
