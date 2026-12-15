# Design

## D1 Family update standard

1. Source: GitHub releases of the server's own repository, built in; no setup needed (`update.json` may still name
   another feed or turn the check off where the server supports it).
2. Channel: a prerelease installation (version with `-`) also gets prereleases, a regular one only regular releases.
3. Only the installed copy updates itself; portable zip and development builds never check.
4. Check silently at start and every six hours while running; the result shows in the footer of the main window.
5. Never install without a yes/no question that names the new version.
6. Before swapping files, ask running server instances (and product helper processes) to exit, then download,
   apply and restart the Manager minimized in the tray. The AI clients start the server again on their next call.
7. On failure show the reason; the running version stays.

## D2 Default feed, schedule, channel, restart

`UpdateSettings.DefaultSource` is `github:trosinde/snow-mcp` (public, no internal URL). A `DispatcherTimer` with
`UpdateSettings.CheckInterval` (6 h) runs in the installed Manager when `checkOnStart` is not false.
`IncludePrereleases(ProductInfo.Version)` sets the prerelease flag of the GitHub source. `ApplyUpdatesAndRestart`
passes `--minimized`, so the Manager comes back in the tray.

## D3 Stopping the servers

The other servers ask their instances to exit over the Manager pipe first. Snow MCP has no such message; Velopack
stops every process running from the install folder before the swap (`snow-mcp.exe`, the session service and, through
its Job Object, Edge). This was verified with v0.1.1 (planning: no Edge or `snow-mcp.exe` left, clients reconnect)
and gives the same result, so no new pipe message is added.
