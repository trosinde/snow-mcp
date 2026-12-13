# Tasks

## 1. Settings and protocol (platform-free)

- [x] 1.1 Settings reader for `%APPDATA%\SnowMcp\settings.json` (`instanceUrl`, https host only) with `SNOWMCP_SETTINGS` / `SNOWMCP_DATA` overrides and the test-only loopback switch – verify: `SettingsTests` (missing file, no `instanceUrl`, http refused, path refused, override)
- [x] 1.2 Pipe protocol: JSON-lines messages `ping`, `status`, `stopEdge`, `call` and responses, 8 MiB limit – verify: `ProtocolTests` (round trip, unknown op, oversized message)
- [x] 1.3 Request check: only `GET`/`POST`, path starting with `/api/`, no absolute URL, no `..` – verify: `RequestCheckTests` incl. the exact message `Only GET and POST below /api/ on the configured instance are allowed.`
- [x] 1.4 Renew-once rule: 401, redirect to another origin or HTML instead of JSON triggers one reload and one repeat – verify: `RenewTests` with a fake page (second 401 returned, no third call)
- [x] 1.5 Idle (10 min) and last-client (30 s) timers on `TimeProvider` – verify: `LifecycleTimerTests` with a manual time provider

## 2. Edge driver (Windows)

- [x] 2.1 CDP client over `ClientWebSocket` (command ids, events, timeouts, `Runtime.evaluate`, `Page.navigate`, `Page.reload`, window bounds, `Browser.close`) – verify: `CdpClientTests` against an in-process WebSocket fake (Linux and Windows)
- [x] 2.2 Edge discovery (App Paths, Program Files) and `Microsoft Edge not found` – verify: `EdgeLocatorTests` with a fake registry/file system
- [x] 2.3 Launcher: `CreateProcess` suspended, Job Object with kill-on-close, resume, read `DevToolsActivePort`, window off-screen – verify: Windows test `JobObjectTests` (child of a closed job is gone within 5 s)
- [x] 2.4 Orphan cleanup by `--user-data-dir` from the process command line – verify: Windows test starts an Edge with a temp profile and one with another profile; only the first is ended
- [x] 2.5 Call script in the page (fetch with `X-UserToken` from `window.g_ck`, `redirect: 'manual'`), token never returned – verify: real-Edge test, fake instance logs header and cookie presence; the evaluate result contains no token
- [x] 2.6 Sign-in detection and MFA window (show centred, wait 2 min, hide; message `Sign-in to <host> did not finish within 2 minutes.`) – verify: real-Edge test with a fake instance that holds `/sp` on a confirmation page; short timeout via test setting

## 3. Session service

- [x] 3.1 `snow-mcp.exe service`: per-user mutex, pipe with SID name and own-user ACL, second start exits 0 – verify: Windows test `ServiceSingleInstanceTests`
- [x] 3.2 Call handling: settings check (`No ServiceNow instance configured. …` without starting Edge), request check, Edge start on demand, renew once – verify: real-Edge test `SessionServiceTests` against the fake instance
- [x] 3.3 Status and `stopEdge`; idle close and last-client exit wired to the timers – verify: real-Edge tests (status `Idle` after stop and after idle, service exits after the last client, no `msedge.exe` with the profile left)
- [x] 3.4 Service log in `%LOCALAPPDATA%\SnowMcpData\logs` with metadata only (op, method, path without query, status, duration) – verify: test scans pipe traffic, log and console for the fake instance's cookie and `g_ck` values: none found

## 4. Client and commands

- [x] 4.1 `SessionClient` in `SnowMcp.Server`: connect with `CurrentUserOnly`, start `snow-mcp.exe service` detached when absent, ping within 15 s, error `Snow MCP session service did not answer within 15 s: <cause>` – verify: `SessionClientTests` (fake connector and starter) and a Windows test with the real service
- [x] 4.2 `snow-mcp.exe check`: `Connected to <host>.` / error, exit code 0 / 1, stderr only, no user data – verify: Windows test against the fake instance; output compared exactly
- [x] 4.3 `taskkill /F` on the service leaves no Edge – verify: real-Edge test kills the service process and checks for `msedge.exe` with the profile within 5 s

## 5. CI and docs

- [x] 5.1 Real-Edge tests run in `Build and test (Windows)` and are skipped on Linux with a reason – verify: CI log shows them passed on Windows, skipped on Linux
- [x] 5.2 `docs/development.md`: session service, settings file, `SNOWMCP_*` overrides, `check` command; `CLAUDE.md` layout updated – verify: owner reads it (moved to the final manual test in `docs/planning.md`, owner decision 2026-12-13)
- [x] 5.3 `openspec validate --all --strict` and the grep for cookie/token output in `src/` (`grep -rniE "g_ck|cookie" src/` shows only the call script and comments) – verify: both pass

## 6. Acceptance

- [x] 6.1 Pull request with all checks green – verify: `gh pr checks`
- [x] 6.2 Manual test on the company laptop (owner): settings with the real instance, `snow-mcp.exe check` prints `Connected to <host>.`, note whether a window appeared (MFA), Edge gone 30 s after the check, session still valid after 1 h – verify: results noted in `docs/spikes/02-session-outside-browser.md` (no instance names) – moved to the final manual test in `docs/planning.md`, owner decision 2026-12-13

## Workflow follow-up

- After merge and 6.2: `openspec archive add-session-service`.
