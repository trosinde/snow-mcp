# Reference

## Command line

`snow-mcp.exe` is in the program folder (`%LOCALAPPDATA%\SnowMcp\current\` when installed). Messages go to stderr; stdout belongs to the MCP protocol.

| Command | What it does |
|---|---|
| `snow-mcp.exe --stdio` | The MCP server `servicenow`. Started by the AI client, not by hand. |
| `snow-mcp.exe check` | Tests the connection through the session service: prints “Connected to <host>.” (exit code 0) or the error (exit code 1). Prints no user data. |
| `snow-mcp.exe approval-demo` | Sends a sample approval request (“Sample item” for “Max Muster”) to the running Manager without any ServiceNow call; prints “Approved.” (exit code 0) or the outcome (exit code 1). |
| `snow-mcp.exe service` | The session service. Started automatically by the first call; one per user. |
| `SnowMcp.Manager.exe` | The Manager. A second start shows the running window. |

## Paths

| Path | Content |
|---|---|
| `%LOCALAPPDATA%\SnowMcp\current\` | Program: `SnowMcp.Manager.exe`, `snow-mcp.exe`, `SnowMcp-Manual.pdf` (installed version) |
| `%APPDATA%\SnowMcp\settings.json` | Instance and portal path |
| `%APPDATA%\SnowMcp\permissions.json` | Catalog rules and tool settings |
| `%APPDATA%\SnowMcp\update.json` | Update source (optional) |
| `%LOCALAPPDATA%\SnowMcpData\EdgeProfile\` | Edge profile of the session service (stored sign-in) |
| `%LOCALAPPDATA%\SnowMcpData\catalog-cache.json` | Catalog cache (metadata only) |
| `%LOCALAPPDATA%\SnowMcpData\logs\calls-<yyyyMMdd>.jsonl` | Tool call log, one JSON line per call, 30 days |
| `%LOCALAPPDATA%\SnowMcpData\logs\service-<yyyyMMdd>.log` | Log of the session service, 30 days |

Snow MCP never writes outside your user profile.

## settings.json

Written by the page “Connection”; you can also create it by hand (e.g. distributed by IT). Comments are allowed and kept.

```json
{
  "instanceUrl": "https://snow.example.local",
  "portalPath": "sp"
}
```

| Key | Meaning | Default |
|---|---|---|
| `instanceUrl` | The instance, `https://<host>[:<port>]` without a path | none – nothing works without it |
| `portalPath` | Service Portal path for links, 1 to 40 letters, digits, `-` or `_` | `sp` |
| `testing` | Settings for automated tests only; do not use | – |

## permissions.json

Written by the page “Catalog & permissions” with “Save”. Keys are `sys_id`s.

```json
{
  "catalogs":   { "a0000000000000000000000000000002": { "read": "Blocked" } },
  "categories": { "b0000000000000000000000000000002": { "order": "Ask" } },
  "items":      { "c0000000000000000000000000000003": { "order": "Allowed" } },
  "peopleLookup": "Allowed",
  "approvals": "Allowed"
}
```

| Key | Values |
|---|---|
| `catalogs.<sys_id>.read` | `Allowed`, `Blocked` |
| `categories.<sys_id>.read` | `Allowed`, `Blocked` |
| `categories.<sys_id>.order` | `Blocked`, `Ask` (`Allowed` counts as `Ask`) |
| `items.<sys_id>.read` | `Allowed`, `Blocked` |
| `items.<sys_id>.order` | `Blocked`, `Ask`, `Allowed` |
| `peopleLookup` | `Allowed`, `Blocked` (default `Allowed`) |
| `approvals` | `Allowed`, `Blocked` (default `Allowed`) |

A missing file means all defaults: Read Allowed, Order Blocked, People lookup and Approvals Allowed. An unknown value counts as not set.

## update.json

| Key | Meaning |
|---|---|
| `source` | `github:<owner>/<repo>`, an `https://` folder, or a local or UNC folder with the release files; default `github:trosinde/snow-mcp`; `""` turns updates off |
| `checkOnStart` | `false` turns off the checks at start and every six hours; default on |

## Links into ServiceNow

| What | Link |
|---|---|
| Item | `https://<instance>/<portal>?id=sc_cat_item&sys_id=<sys_id>` |
| Category | `https://<instance>/<portal>?id=sc_category&sys_id=<sys_id>` |
| Request | `https://<instance>/<portal>?id=ticket&table=sc_request&sys_id=<sys_id>` |
| Approval | `https://<instance>/<portal>?id=approval&table=sysapproval_approver&sys_id=<sys_id>` |

## Time limits

| What | Value |
|---|---|
| Approval window (“Ask”) | 2 minutes, then denied |
| Sign-in with confirmation (MFA) | 2 minutes |
| Edge closes after the last call | 10 minutes |
| Session service ends after the last client | 30 seconds |
| Session service must answer a client | 15 seconds |
| Status refresh on “Connection” | every 5 seconds while shown |
| Log retention | 30 days |
