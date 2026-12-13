# Proposal

## Why

Spike 2 showed that the ServiceNow session is bound to the browser: the same cookies and `X-UserToken` give 401 from
any other process, but 200 as `fetch` inside Edge. Every later feature (catalog, ordering, approvals) therefore needs
one component that owns a signed-in Edge and runs the ServiceNow REST calls inside it, and that never leaves Edge
processes behind. It is the riskiest part of the architecture and blocks everything else, so it comes first.

## What Changes

- New session service: a separate background process `snow-mcp.exe service`, one per Windows user. It owns exactly one
  hidden Edge with its own profile folder `%LOCALAPPDATA%\SnowMcpData\EdgeProfile`, drives it with an own Chrome
  DevTools protocol (CDP) client and runs every ServiceNow REST call as `fetch` inside the instance page.
- Sign-in from Edge without any user input; the Edge window is shown only when the company sign-in needs a
  confirmation (MFA). Expired session: reload once and repeat the call once.
- Edge lifecycle: Windows Job Object (kill on close), idle close after 10 minutes, close when the last client
  disconnects, on service exit and on crash; on start, orphaned Edge processes with the service's profile folder are
  killed. Pipe commands for status and "Stop Edge" for the Manager.
- Named pipe per user (current user only) with a small JSON protocol; only same-origin `GET` and `POST` calls below
  `/api/` are accepted.
- Client side in `snow-mcp.exe`: connects to the pipe, starts the service when it is not there and checks that it
  answers, with a clear error when it does not (lesson from the intranet scraper).
- Instance URL from `%APPDATA%\SnowMcp\settings.json` (`instanceUrl`) until the Manager's Connection page exists.
- Command `snow-mcp.exe check`: reads the current user through the service and prints whether the connection works,
  for the manual test on the company laptop.

## Capabilities

### New Capabilities
- `session-service`: the per-user background process that owns the one Edge, runs ServiceNow calls inside it, keeps
  the session alive and guarantees the Edge lifecycle; its pipe protocol and how clients start and reach it.

### Modified Capabilities
- none

## Impact

- New code in `SnowMcp.Core` (pipe protocol, CDP client, session service, Edge lifecycle, Job Object) and
  `SnowMcp.Server` (`service` and `check` commands, service client). No new NuGet package: CDP runs over
  `System.Net.WebSockets` from the .NET base library.
- No MCP tools, no Manager UI yet: the MCP SDK, the Connection page and the Edge status in the Manager come with the
  following changes and use the pipe commands defined here.
- Session values (cookies, `g_ck`) stay inside Edge: the call script reads `g_ck` in the page, so the token never
  reaches .NET memory, the pipe, logs or files.
- Windows only at runtime (Edge, Job Object, named pipe ACL); protocol, request checks, retry and idle logic are
  testable on Linux.
- Out of scope: catalog, permissions, ordering, approvals, MCP tools, Manager pages, release packaging.
