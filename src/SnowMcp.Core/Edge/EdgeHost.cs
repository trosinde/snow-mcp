using System.Runtime.Versioning;
using System.Text.Json;
using System.Text.Json.Nodes;
using SnowMcp.Core.Session;

namespace SnowMcp.Core.Edge;

/// <summary>
/// The one Edge of the session service (spec session-service, design D5–D7): started on demand inside a Job Object,
/// off-screen, with its own profile folder; shown only for a sign-in confirmation. Calls run as <c>fetch</c> in the
/// instance page; the token is read inside the page and never returned.
/// </summary>
/// <param name="dataDirectory">Data folder that holds <paramref name="profileDirectory"/>; checked before a forget deletes it.</param>
[SupportedOSPlatform("windows")]
public sealed class EdgeHost(string profileDirectory, EdgeLocator locator, TimeProvider time, string? dataDirectory = null) : IEdgeHost, IInstancePage, IAsyncDisposable
{
    private const string ReloadMarker = "__snowMcpReload";
    private static readonly TimeSpan Poll = TimeSpan.FromMilliseconds(500);

    private readonly SemaphoreSlim _gate = new(1, 1);
    private EdgeProcess? _process;
    private CdpClient? _cdp;
    private string? _sessionId;
    private string? _targetId;
    private Uri? _portal;
    private volatile EdgeState _state = EdgeState.Idle;

    public EdgeState State => _state;

    /// <summary>Main process id of the running Edge, for tests; null when idle.</summary>
    public int? ProcessId => _process?.ProcessId;

    public async Task<IInstancePage> EnsureStartedAsync(Uri portalUrl, SessionTiming timing, CancellationToken cancellationToken)
    {
        ArgumentNullException.ThrowIfNull(portalUrl);
        ArgumentNullException.ThrowIfNull(timing);
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (IsAlive())
            {
                if (_portal != portalUrl)
                {
                    _portal = portalUrl;
                    await NavigateAsync(portalUrl, cancellationToken).ConfigureAwait(false);
                    await WaitSignedInAsync(timing, cancellationToken).ConfigureAwait(false);
                }

                return this;
            }

            await StopCoreAsync().ConfigureAwait(false);
            await StartWithRetryAsync(portalUrl, cancellationToken).ConfigureAwait(false);
            await WaitSignedInAsync(timing, cancellationToken).ConfigureAwait(false);
            return this;
        }
        catch (Exception ex) when (ex is not OperationCanceledException and not SessionException)
        {
            await StopCoreAsync().ConfigureAwait(false);
            throw new SessionException($"Edge could not be started: {ex.Message}", ex);
        }
        catch
        {
            if (_state != EdgeState.Unavailable)
            {
                await StopCoreAsync().ConfigureAwait(false);
            }

            throw;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task StopAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            await StopCoreAsync().ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// Forget request (design D5 of add-connection-page): under the same gate as a start, so a call waits until the
    /// folder is gone and then starts a new Edge with an empty profile.
    /// </summary>
    public async Task ForgetAsync()
    {
        await _gate.WaitAsync().ConfigureAwait(false);
        try
        {
            await StopCoreAsync().ConfigureAwait(false);
            var data = dataDirectory ?? Path.GetDirectoryName(Path.GetFullPath(profileDirectory)) ?? "";
            if (!EdgeProfileGuard.IsServiceProfile(profileDirectory, data))
            {
                throw new SessionException(SessionErrors.ForgetFailed("the folder is not the Edge profile of Snow MCP"));
            }

            OrphanCleaner.KillEdgeUsing(profileDirectory);
            await EdgeProfileGuard.DeleteAsync(profileDirectory, time).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<PageResponse> FetchAsync(string method, string path, string? body, CancellationToken cancellationToken)
    {
        var cdp = _cdp ?? throw new PageGoneException("Edge is not running.");
        var expression = CallScript(method, path, body);
        JsonElement result;
        try
        {
            result = await cdp.SendAsync("Runtime.evaluate", new JsonObject
            {
                ["expression"] = expression,
                ["awaitPromise"] = true,
                ["returnByValue"] = true,
            }, _sessionId, cancellationToken).ConfigureAwait(false);
        }
        catch (CdpException ex)
        {
            throw new PageGoneException(ex.Message, ex);
        }
        catch (IOException ex)
        {
            throw new PageGoneException(ex.Message, ex);
        }
        catch (TimeoutException ex)
        {
            // A hung Edge never recovers by itself: end it, so the renew step starts a fresh one.
            await StopAsync().ConfigureAwait(false);
            throw new PageGoneException(ex.Message, ex);
        }

        if (result.TryGetProperty("exceptionDetails", out var details))
        {
            var text = details.TryGetProperty("exception", out var e) && e.TryGetProperty("description", out var d) ? d.GetString() : details.GetRawText();
            throw new PageGoneException($"The call failed in Edge: {FirstLine(text)}");
        }

        var value = result.GetProperty("result").GetProperty("value");
        return new PageResponse(
            value.GetProperty("status").GetInt32(),
            value.GetProperty("contentType").GetString() ?? "",
            value.GetProperty("body").GetString() ?? "");
    }

    public async Task ReloadAsync(SessionTiming timing, CancellationToken cancellationToken)
    {
        await _gate.WaitAsync(cancellationToken).ConfigureAwait(false);
        try
        {
            if (_portal is null || !IsAlive())
            {
                throw new PageGoneException("Edge is not running.");
            }

            await NavigateAsync(_portal, cancellationToken).ConfigureAwait(false);
            await WaitSignedInAsync(timing, cancellationToken).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
    }

    /// <summary>
    /// The fixed call script (design D5). Method, path and body are JSON string literals, so they are data only.
    /// The token is read from the page and sent as header; the result carries status, content type and text only.
    /// </summary>
    internal static string CallScript(string method, string path, string? body)
    {
        var m = JsonSerializer.Serialize(method);
        var p = JsonSerializer.Serialize(path);
        var b = body is null ? "null" : JsonSerializer.Serialize(body);
        return $$"""
            (async () => {
              const body = {{b}};
              const headers = { 'Accept': 'application/json', 'X-UserToken': String(window.g_ck || '') };
              if (body !== null) { headers['Content-Type'] = 'application/json'; }
              const r = await fetch({{p}}, { method: {{m}}, headers, body, credentials: 'same-origin', redirect: 'manual', cache: 'no-store' });
              const text = r.type === 'opaqueredirect' ? '' : await r.text();
              return { status: r.type === 'opaqueredirect' ? 0 : r.status, contentType: r.headers.get('content-type') || '', body: text };
            })()
            """;
    }

    private bool IsAlive() => _process is { HasExited: false } && _cdp is { IsClosed: false } && _sessionId is not null;

    /// <summary>An Edge that ends at once is started a second time after its leftovers are cleaned; then the exit code is reported.</summary>
    private async Task StartWithRetryAsync(Uri portalUrl, CancellationToken cancellationToken)
    {
        try
        {
            await StartCoreAsync(portalUrl, cancellationToken).ConfigureAwait(false);
        }
        catch (EdgeEndedException)
        {
            await StopCoreAsync().ConfigureAwait(false);
            await Task.Delay(TimeSpan.FromSeconds(1), time, cancellationToken).ConfigureAwait(false);
            try
            {
                await StartCoreAsync(portalUrl, cancellationToken).ConfigureAwait(false);
            }
            catch (EdgeEndedException ex)
            {
                throw new SessionException($"Edge ended right after the start (exit code {ex.ExitCode}).", ex);
            }
        }
    }

    private sealed class EdgeEndedException(uint exitCode) : Exception("Edge ended right after the start.")
    {
        public uint ExitCode { get; } = exitCode;
    }

    private async Task StartCoreAsync(Uri portalUrl, CancellationToken cancellationToken)
    {
        var edge = locator.Find();
        if (edge is null)
        {
            _state = EdgeState.Unavailable;
            throw new SessionException(SessionErrors.EdgeNotFound);
        }

        OrphanCleaner.KillEdgeUsing(profileDirectory);
        Directory.CreateDirectory(profileDirectory);
        var portFile = Path.Combine(profileDirectory, "DevToolsActivePort");
        File.Delete(portFile);

        _process = EdgeProcess.Start(edge, EdgeArguments.Build(profileDirectory, portalUrl));
        _portal = portalUrl;
        var socketUrl = await ReadDevToolsUrlAsync(portFile, cancellationToken).ConfigureAwait(false);
        _cdp = await CdpClient.ConnectAsync(socketUrl, cancellationToken).ConfigureAwait(false);

        var (targetId, onInstance) = await FindPageTargetAsync(portalUrl, cancellationToken).ConfigureAwait(false);
        _targetId = targetId;
        var attached = await _cdp.SendAsync("Target.attachToTarget", new JsonObject { ["targetId"] = _targetId, ["flatten"] = true },
            cancellationToken: cancellationToken).ConfigureAwait(false);
        _sessionId = attached.GetProperty("sessionId").GetString();
        _state = EdgeState.Running;
        if (!onInstance)
        {
            await NavigateAsync(portalUrl, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task<Uri> ReadDevToolsUrlAsync(string portFile, CancellationToken cancellationToken)
    {
        var deadline = time.GetUtcNow() + TimeSpan.FromSeconds(20);
        while (time.GetUtcNow() < deadline)
        {
            if (_process!.HasExited)
            {
                throw new EdgeEndedException(_process.ExitCode);
            }

            try
            {
                var lines = await File.ReadAllLinesAsync(portFile, cancellationToken).ConfigureAwait(false);
                if (lines.Length >= 2 && int.TryParse(lines[0], out var port) && port > 0)
                {
                    return new Uri($"ws://127.0.0.1:{port}{lines[1].Trim()}");
                }
            }
            catch (IOException)
            {
                // Not written yet.
            }

            await Task.Delay(Poll, time, cancellationToken).ConfigureAwait(false);
        }

        throw new SessionException("Edge did not open its DevTools port within 20 s.");
    }

    /// <summary>The tab showing the instance; after 10 s the first tab (it is navigated to the instance then).</summary>
    private async Task<(string TargetId, bool OnInstance)> FindPageTargetAsync(Uri portalUrl, CancellationToken cancellationToken)
    {
        var origin = portalUrl.GetLeftPart(UriPartial.Authority);
        var deadline = time.GetUtcNow() + TimeSpan.FromSeconds(10);
        while (true)
        {
            var targets = await _cdp!.SendAsync("Target.getTargets", cancellationToken: cancellationToken).ConfigureAwait(false);
            var pages = targets.GetProperty("targetInfos").EnumerateArray()
                .Where(t => t.GetProperty("type").GetString() == "page")
                .Select(t => (Id: t.GetProperty("targetId").GetString()!, Url: t.GetProperty("url").GetString() ?? ""))
                .ToList();
            var onInstance = pages.FirstOrDefault(p => p.Url.StartsWith(origin, StringComparison.OrdinalIgnoreCase));
            if (onInstance.Id is not null)
            {
                return (onInstance.Id, true);
            }

            if (time.GetUtcNow() > deadline)
            {
                return pages.Count > 0 ? (pages[0].Id, false) : throw new SessionException("Edge opened no page.");
            }

            await Task.Delay(Poll, time, cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task NavigateAsync(Uri url, CancellationToken cancellationToken)
    {
        // Marks the current document, so the sign-in check waits for the new one.
        await TryEvaluateAsync($"window.{ReloadMarker} = true", cancellationToken).ConfigureAwait(false);
        await _cdp!.SendAsync("Page.navigate", new JsonObject { ["url"] = url.AbsoluteUri }, _sessionId, cancellationToken).ConfigureAwait(false);
    }

    private async Task WaitSignedInAsync(SessionTiming timing, CancellationToken cancellationToken)
    {
        var silentUntil = time.GetUtcNow() + timing.SilentSignIn;
        while (time.GetUtcNow() < silentUntil)
        {
            if (await IsSignedInAsync(cancellationToken).ConfigureAwait(false))
            {
                return;
            }

            await Task.Delay(Poll, time, cancellationToken).ConfigureAwait(false);
        }

        // The sign-in waits for a confirmation (MFA): show the window, wait, hide it again.
        _state = EdgeState.SigningIn;
        await SetWindowAsync(visible: true, cancellationToken).ConfigureAwait(false);
        var until = time.GetUtcNow() + timing.SignInTimeout;
        while (time.GetUtcNow() < until)
        {
            if (await IsSignedInAsync(cancellationToken).ConfigureAwait(false))
            {
                await SetWindowAsync(visible: false, cancellationToken).ConfigureAwait(false);
                _state = EdgeState.Running;
                return;
            }

            await Task.Delay(Poll, time, cancellationToken).ConfigureAwait(false);
        }

        var host = _portal?.Host ?? "the instance";
        await StopCoreAsync().ConfigureAwait(false);
        throw new SessionException(SessionErrors.SignInTimeout(host));
    }

    /// <summary>
    /// Signed in = the page is on the instance origin, has a token, and the instance accepts it for the current user.
    /// A token alone is not enough: the public portal page hands one to guests too. The value itself is never read.
    /// </summary>
    private async Task<bool> IsSignedInAsync(CancellationToken cancellationToken)
    {
        var origin = JsonSerializer.Serialize(_portal!.GetLeftPart(UriPartial.Authority));
        var ready = await TryEvaluateAsync(
            $"location.origin === {origin} && !window.{ReloadMarker} && document.readyState !== 'loading' && typeof window.g_ck === 'string' && window.g_ck.length > 0",
            cancellationToken).ConfigureAwait(false);
        if (ready is not { ValueKind: JsonValueKind.True })
        {
            return false;
        }

        var accepted = await TryEvaluateAsync(
            "fetch('/api/now/ui/user/current_user', { headers: { 'Accept': 'application/json', 'X-UserToken': String(window.g_ck || '') }, credentials: 'same-origin', redirect: 'manual', cache: 'no-store' }).then(r => r.status === 200, () => false)",
            cancellationToken, awaitPromise: true).ConfigureAwait(false);
        return accepted is { ValueKind: JsonValueKind.True };
    }

    private async Task<JsonElement?> TryEvaluateAsync(string expression, CancellationToken cancellationToken, bool awaitPromise = false)
    {
        try
        {
            var result = await _cdp!.SendAsync("Runtime.evaluate", new JsonObject { ["expression"] = expression, ["returnByValue"] = true, ["awaitPromise"] = awaitPromise },
                _sessionId, cancellationToken).ConfigureAwait(false);
            return result.TryGetProperty("result", out var r) && r.TryGetProperty("value", out var v) ? v : null;
        }
        catch (Exception ex) when (ex is CdpException or TimeoutException)
        {
            return null; // navigation in progress
        }
        catch (IOException ex)
        {
            throw new SessionException("Edge closed during the sign-in.", ex);
        }
    }

    private async Task SetWindowAsync(bool visible, CancellationToken cancellationToken)
    {
        var window = await _cdp!.SendAsync("Browser.getWindowForTarget", new JsonObject { ["targetId"] = _targetId }, cancellationToken: cancellationToken)
            .ConfigureAwait(false);
        var windowId = window.GetProperty("windowId").GetInt32();
        await _cdp.SendAsync("Browser.setWindowBounds", new JsonObject
        {
            ["windowId"] = windowId,
            ["bounds"] = new JsonObject { ["windowState"] = "normal" },
        }, cancellationToken: cancellationToken).ConfigureAwait(false);
        var position = visible ? 120 : EdgeArguments.HiddenPosition;
        await _cdp.SendAsync("Browser.setWindowBounds", new JsonObject
        {
            ["windowId"] = windowId,
            ["bounds"] = new JsonObject { ["left"] = position, ["top"] = visible ? 80 : position, ["width"] = 1000, ["height"] = 760 },
        }, cancellationToken: cancellationToken).ConfigureAwait(false);
        if (visible)
        {
            await _cdp.SendAsync("Page.bringToFront", sessionId: _sessionId, cancellationToken: cancellationToken).ConfigureAwait(false);
        }
    }

    private async Task StopCoreAsync()
    {
        var cdp = _cdp;
        var process = _process;
        _cdp = null;
        _process = null;
        _sessionId = null;
        _targetId = null;
        if (cdp is not null)
        {
            try
            {
                using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(3));
                await cdp.SendAsync("Browser.close", cancellationToken: cts.Token).ConfigureAwait(false);
            }
            catch (Exception ex) when (ex is CdpException or IOException or TimeoutException or OperationCanceledException)
            {
                // Edge may close the connection before it answers.
            }

            await cdp.DisposeAsync().ConfigureAwait(false);
        }

        if (process is not null)
        {
            process.WaitForExit(TimeSpan.FromSeconds(5));
            process.Dispose(); // ends whatever is left in the job
        }

        if (_state != EdgeState.Unavailable)
        {
            _state = EdgeState.Idle;
        }
    }

    private static string FirstLine(string? text) => (text ?? "").Split('\n', 2)[0].Trim();

    public async ValueTask DisposeAsync()
    {
        await StopAsync().ConfigureAwait(false);
        _gate.Dispose();
    }
}
