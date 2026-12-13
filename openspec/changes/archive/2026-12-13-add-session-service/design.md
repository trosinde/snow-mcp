# Design

## Context

See proposal.md for the motivation and `specs/session-service/spec.md` for the behaviour. The repository holds only the
skeleton from `setup-repository`. Owner decisions of 2026-12-13: the session service is its own process (not hosted in
the Manager), MCP runs in `snow-mcp.exe` (as in AzDO MCP, only ServiceNow calls go over the pipe), and Edge is driven
by an own CDP client instead of Playwright. Spike 2: sign-in was silent with a fresh profile folder (visible window),
headless not tested; `g_ck` stable; session lifetime not measured.

## Goals / Non-Goals

**Goals:**
- A tested, reusable "ServiceNow call through Edge" path that later changes only consume (`ISnowSession`).
- The Edge lifecycle requirement proven by automated tests on the Windows runner with the real Edge.

**Non-Goals:**
- MCP SDK, tools, Manager pages (status and "Stop Edge" UI), approval IPC to the Manager.
- Several instances or several Edge profiles; proxy settings.

## Decisions

### D1 One executable, mode `service`
The service is `snow-mcp.exe service`, not a separate exe. Clients start it with their own path, so there is no
second file to find, sign and update. Alternative: `SnowMcp.Service.exe` – one more project and self-contained output
for no gain. Started with `UseShellExecute = false`, `CreateNoWindow = true`, detached from the client (no inherited
handles), so a client exit does not end it.

### D2 Code placement
- `SnowMcp.Core/Session/`: pipe protocol (JSON lines), request check, retry rule, idle and last-client timers on
  `TimeProvider`, `ISnowSession` client interface. Platform-free, unit-tested on Linux.
- `SnowMcp.Core/Edge/`: CDP client (`ClientWebSocket`, JSON messages with ids), Edge discovery, launcher, Job Object
  and orphan cleanup (P/Invoke, `[SupportedOSPlatform("windows")]`).
- `SnowMcp.Server`: `service` and `check` commands, `SessionClient` (pipe connect, start, ping).
No new package (base library only), so no owner approval needed.

### D3 Single-instance and pipe
Named mutex `Local\SnowMcp.Session.<SID>`; pipe `SnowMcp.Session.<SID>`, created with `PipeOptions.CurrentUserOnly`
and an ACL for the current user only (as the intranet scraper and AzDO MCP). One pipe connection per client; the
client keeps it open while it runs, which is how the service counts clients.

### D4 Protocol
One JSON object per line, UTF-8. Requests: `{"id":1,"op":"ping"}`, `{"op":"status"}`, `{"op":"stopEdge"}`,
`{"op":"call","method":"GET","path":"/api/...","body":<json or null>}`. Responses carry `id`, `ok`, and either
`status`, `contentType`, `body` or `error` (message as in the spec). Max message 8 MiB. Calls from one client may run
concurrently; Edge runs them in one page, ServiceNow handles the concurrency.

### D5 Call inside the page
The service evaluates a fixed script with `Runtime.evaluate` (`awaitPromise: true`, `returnByValue: true`), with method,
path and body passed as JSON string literals:
`fetch(path, {method, headers: {'X-UserToken': window.g_ck, 'Accept': 'application/json', 'Content-Type': ...},
body, credentials: 'same-origin', redirect: 'manual'})` and returns status, content type and text. `g_ck` is read
inside the page and never returned. Client-provided script never runs; only the path and body are data.

### D6 Edge launch and sign-in
Edge path from `HKCU`/`HKLM` `App Paths\msedge.exe`, then `%ProgramFiles(x86)%\Microsoft\Edge\Application`.
Arguments: `--user-data-dir=<EdgeProfile> --remote-debugging-port=0 --no-first-run --no-default-browser-check
--window-position=-32000,-32000 <instance>/sp`. The DevTools port is read from `<EdgeProfile>\DevToolsActivePort`.
The window starts off-screen (not `--headless`) because spike 2 proved silent sign-in only with a real window and the
same window must be shown for MFA: "show" = `Browser.setWindowBounds` to a centred position and `windowState normal`,
"hide" = back off-screen. Signed in = the page's origin is the instance and `window.g_ck` is a non-empty string.
Alternative `--headless=new`: untested for SSO and needs a second, visible Edge for MFA – rejected for now.

### D7 Lifecycle
Job Object with `JOB_OBJECT_LIMIT_KILL_ON_JOB_CLOSE`; Edge is started via `CreateProcess` with
`CREATE_SUSPENDED`, assigned to the job, then resumed, so no child escapes before assignment. The job handle is held
only by the service, so the OS closes it on crash or `taskkill /F`. Idle timer 10 min after the last call, last-client
timer 30 s, both on `TimeProvider` for tests. "Stop Edge" and idle close: CDP `Browser.close`, then terminate the job
after 5 s.

### D8 Orphan cleanup
Enumerate `msedge.exe` processes and read each command line with `NtQueryInformationProcess`
(`ProcessCommandLineInformation`); end those whose `--user-data-dir` equals the profile folder (case-insensitive,
full path). Processes of other users are not readable and are skipped. Alternative WMI (`Win32_Process`) needs
`System.Management` – a new package.

### D9 Settings
`%APPDATA%\SnowMcp\settings.json` with `instanceUrl` (https only, host without path). `SNOWMCP_DATA` and
`SNOWMCP_SETTINGS` override the folders for tests and manual runs, so the real profile stays untouched. Read on every
call, so a changed URL applies to the next call (Edge navigates to the new instance).

### D10 Tests on the Windows runner with the real Edge
`windows-latest` has Edge. An integration test starts an `HttpListener` on `http://127.0.0.1:<port>` as fake instance
(`/sp` sets `window.g_ck` and a cookie; `/api/now/ui/user/current_user` returns 200 only with both, 401 once on demand),
runs the service against it, and checks: call succeeds, header and cookie arrived, retry once, refused paths send
nothing, idle close, stop, last-client exit, `taskkill /F` leaves no `msedge.exe`, orphan cleanup. `http` and loopback
are allowed only in the test settings (`allowLoopbackHttpForTests`), never by the product settings. Linux runs the
platform-free tests only.

## Risks / Trade-offs

- [SSO does not complete off-screen, or MFA every time] → manual test on the company laptop (task 6.2); fallback: show
  the window minimised on first sign-in.
- [Own CDP client is more code than Playwright] → only five CDP methods are used (`Runtime.evaluate`,
  `Page.navigate`, `Page.reload`, `Browser.getWindowForTarget`/`setWindowBounds`, `Browser.close`); covered by the
  real-Edge tests.
- [The service is a generic authenticated proxy for the user's ServiceNow] → own user only (pipe ACL), only `/api/`
  on the configured instance, only `GET`/`POST`; tools and permissions on the `snow-mcp.exe` side come next.
- [Edge updates change `DevToolsActivePort` or flags] → test with the runner's current Edge on every PR.
- [Session lifetime unknown] → renew-once rule; lifetime measured in the manual test.

## Open Questions

- Does the company SSO complete in an off-screen window? Answered by the manual test (task 6.2), does not change the
  spec: the MFA path covers a visible window.
