# Snow MCP – Concept

Status: draft, 2026-12-13 · Owner: trosinde · Architecture decided by [spike 2](../spikes/02-session-outside-browser.md): variant B (pipe service)

Derived from [docs/planning.md](../planning.md), which is the source of truth. On any conflict, the planning document wins; change it there first, then here.

## 1 Goal and scope

An AI assistant (Claude Code, GitHub Copilot, OpenCode) can search the ServiceNow service catalog, read item forms, order items, follow the status of own requests and list the approvals waiting for the user – with the user's normal company sign-in, without an API key and without an OAuth client from the ServiceNow admins.

Typical uses: software licences (add, remove, transfer), onboarding requests, access requests.

| In scope | Out of scope |
|---|---|
| Service catalog: catalogs, categories, items, form variables | Incidents, changes, problems, knowledge |
| Ordering an item (`order_now`) | Cancelling or changing a request |
| Status of own requests and their approvals | Approving or rejecting through the MCP |
| Approvals waiting for me (list, details, link) | |
| Lazy loading of very large catalogs | Offline use |

## 2 Frame (same as the other MCP servers)

Template: AzDO MCP, client page in the state of AzDO-mcp #7.

- .NET, Windows only, WPF Manager in the tray, English only (UI, messages, manual, docs).
- Install per user without admin rights with Velopack, plus a ZIP. Updates through the Manager footer.
- Self-signed code signing, repo hardening, CI checks, manual in the release output, README from the user's view, "Getting started" deck in the family look.
- Spec-driven with OpenSpec.
- Names: repo `trosinde/snow-mcp`, server `snow-mcp.exe`, Manager `SnowMcp.Manager.exe`, MCP server name `servicenow`.

## 3 Architecture

### 3.1 Components

| Component | Job |
|---|---|
| `snow-mcp.exe` | MCP server (stdio), started by each client |
| `SnowMcp.Manager.exe` | Tray app: connection, catalog and permissions, log, client setup, approval windows |
| Session service | Owns one hidden Edge, runs all calls as `fetch` in it, renews the session, keeps the Edge lifecycle (3.4) |
| Catalog cache | Catalogs, categories, loaded items, permissions |

### 3.2 Sign-in

Spike 1 showed: ServiceNow REST accepts session cookie + `X-UserToken` (`g_ck`) instead of Basic or OAuth, for reading and ordering.

- The user never signs in by hand and never copies values.
- The session service starts a hidden Edge with its own profile folder (spike 2: sign-in silent with a fresh folder), opens the instance, the company SSO signs in through Windows, then cookies and `g_ck` are read via the DevTools protocol.
- If the sign-in asks for a confirmation (MFA), the Edge window is shown once.
- When the session expires (redirect, 401, HTML instead of JSON), the provider renews it silently and repeats the call once.
- The building block comes from the intranet scraper.

### 3.3 Variants – decided by spike 2: **B**

| | A: stdio only (default) | B: stdio + pipe service (fallback) |
|---|---|---|
| When | Session works outside the browser | Session is bound to the browser |
| How | First client gets the session and stores it in the Windows Credential Manager; all clients call ServiceNow directly with `HttpClient` | One central service owns one Edge; stdio adapters forward calls over a named pipe; calls run as `fetch` in Edge |
| Edge instances | one, only while signing in | one, permanently |
| Risk | none known | service not listening (seen in the intranet scraper) → adapter starts and checks the service itself, with a clear error |

Spike 2 result: the session is bound to the browser (outside Edge 401, inside Edge 200), so variant B. Sign-in was silent, HttpOnly cookies are readable but unusable outside Edge, `g_ck` did not rotate; session lifetime (1 h / 4 h) is not measured yet.

### 3.4 Edge lifecycle (requirement)

The final solution must never leave Edge processes running in the background.
- One Edge only, own profile folder, started and tracked by the service with a Job Object (kill on close).
- Closed when idle (e.g. 10 min; restarted on the next call), when the last adapter disconnects, on service exit and on crash.
- On start the service kills orphaned Edge processes that use its profile folder before launching a new one.
- The Manager shows whether Edge is running and has "Stop Edge".
- Test: after shutdown no `msedge.exe` with the service's profile folder remains.

## 4 Catalog

- After the instance URL is set, the Manager loads catalogs and categories only.
- Items load when a category is opened, 50 per page; "Load 50 more" for the next page.
- Loaded data goes into the local cache; "Refresh" reloads. The full catalog is never loaded, so size does not matter.
- Item details and form variables load on demand (`/api/sn_sc/servicecatalog/items/<sys_id>`).

## 5 Search

- Server-side in ServiceNow (`/api/sn_sc/servicecatalog/items?sysparm_text=`), so it finds items never loaded.
- In the Manager and as a tool for the assistant. Hits go into the cache.
- Items with Read blocked are removed from results before the assistant sees them.

## 5a Open in ServiceNow

- Every item and category name in the Manager is a link that opens it in ServiceNow in the default browser.
  - Item: `https://<instance>/<portal>?id=sc_cat_item&sys_id=<sys_id>`
  - Category: `https://<instance>/<portal>?id=sc_category&sys_id=<sys_id>`
  - Request: `https://<instance>/<portal>?id=ticket&table=sc_request&sys_id=<sys_id>`
- Portal path is a setting on the Connection page, default `sp` (worked in spike 1).
- Also in the approval window (item name) and in the log (item, REQ number).
- Tool answers carry the same `url` per item and request, so the assistant can give the link to the user.

## 6 Permissions

Names as in the other servers: Allowed, Ask, Blocked.

| Action | Default | Settable on | Rule |
|---|---|---|---|
| Read (search, details, status) | Allowed | catalog, category, item | Blocked = invisible to the assistant, also in search |
| Order | Blocked | category: up to Ask; item: Ask or Allowed | Allowed only per item |

- Inheritance catalog → category → item; the deepest level that is set applies. New items inherit.
- Item in several categories: the strictest rule wins.
- Read blocked also blocks ordering.
- Ask: approval window, denied after 2 minutes without an answer. The window only allows or denies this one call; it has no "Always allow" option – rules change only on the Catalog & permissions page.
- People lookup (`snow_find_user`): own setting, Allowed / Blocked, default Allowed; read-only, so no Ask.
- Approvals (`snow_list_my_approvals`): own setting, Allowed / Blocked, default Allowed.

## 7 MCP tools

| Tool | Purpose | Permission |
|---|---|---|
| `snow_search_items` | Search catalog items | Read |
| `snow_list_categories` | Catalogs, categories, items of one category page by page | Read |
| `snow_get_item` | Item details and form variables incl. choice values | Read |
| `snow_find_user` | Resolve a person for reference variables | People lookup |
| `snow_order_item` | Order an item with its variables | Order |
| `snow_get_request` | Status of an own request (REQ, RITM, approvals) | Read |
| `snow_list_my_requests` | Own open requests | Read |
| `snow_list_my_approvals` | Approvals waiting for me, with details and link | Approvals |

Every answer about an item or request contains its `url` (section 5a). No answer contains cookies, tokens or headers. Without a connection the server tells the assistant to open the Manager.

## 8 Ordering and approval

1. Assistant calls `snow_order_item` with item and variables.
2. Server checks Read and Order of the item and validates mandatory variables against `snow_get_item`.
3. Allowed → order. Ask → approval window in the Manager (item with link, path, rule, form values, price, who it is for, countdown). Blocked → refused with the reason.
4. Answer to the assistant: REQ number, request `sys_id` and link. Approvals inside ServiceNow still apply.
5. Every call goes to the log.

## 8a Approvals waiting for me

Confirmed by [spike 3](../spikes/03-pending-approvals.md): query `approver IN (me, delegators)`, details from the raw `document_id` (`sc_req_item`) and `sc_item_option_mtom`, link `/<portal>?id=approval&table=sysapproval_approver&sys_id=<sys_id>`.

- `snow_list_my_approvals` lists approvals in state requested where the user is approver, including delegated ones.
- Per entry: item, for whom, opened by, short description, price and form values where readable, age, due date, link to the approval in ServiceNow.
- For a morning routine of the assistant: Snow MCP provides the tool with a filter "since"; the routine (prompt or scheduled task) runs in the assistant. No scheduler and no notification in the Manager. Approving and rejecting stay in ServiceNow.
- Permission "Approvals": Allowed / Blocked, default Allowed (read-only).

## 9 Manager UI

Design: [Snow MCP Manager – UI](https://claude.ai/artifact/HZcEH5N6RgVjuKmoGze9g4) (private link, owner only).

| Page | Content |
|---|---|
| Overview | Connection, sign-in, active clients |
| Connection | Instance URL, portal path, Edge state and "Stop Edge", sign-in state, test, sign in again, sign out, cache figures |
| Catalog & permissions | Tree catalog → category → item, names link to ServiceNow, Read and Order per level, inherited values faded, search, filter, "Load 50 more" |
| Log | Every call with rule and result |
| MCP clients | Copied 1:1 from AzDO MCP |
| Settings | Updates, autostart |

Tray icon: petrol rounded square with snowflake and mint dot.

## 10 MCP client setup

Copied 1:1 from AzDO MCP (AzDO-mcp #7); code and OpenSpec spec only renamed. Three cards (Claude, GitHub Copilot, OpenCode) with CLI | Desktop, OpenCode Windows | WSL, folded setup prompt and test question per side, comment-preserving JSON editor, timestamped backup `<file>.snow-mcp-backup-<timestamp>`, "Added" / "Not added", no "Remove entry". Prompts contain no instance URL and no session data.

Test question: "Do I have pending approvals in ServiceNow?"

## 11 Data and storage

| What | Where |
|---|---|
| Program | `%LOCALAPPDATA%\SnowMcp\` |
| Log, cache | `%LOCALAPPDATA%\SnowMcpData\` (survives uninstall) |
| Settings, permissions | `%APPDATA%\SnowMcp\` |
| Session (cookies, token) | in memory of the session service only (variant B); never on disk |

## 12 Security

- Session values are treated like a password: never logged, never in cache, settings, tool answers or error messages.
- Orders appear in ServiceNow as actions of the user. Approval by IT security and the ServiceNow platform team before release.
- Default Order = Blocked; Allowed only per item; Ask with timeout.
- Tool input is data, not instructions; free-text variables are passed as values only.
- The official alternative stays an OAuth client from the ServiceNow admins; the session provider is built so it can be swapped for OAuth later.

## 13 Tests

- Unit tests: permission resolution (inheritance, several categories, Read blocks Order), variable validation, cache paging, link building.
- Contract tests against recorded ServiceNow responses (anonymised).
- Test that no log or cache file contains cookie or token values.
- Manual test on the company laptop: sign-in, search, read, open in ServiceNow, one approved order.

## 14 Open points

| Topic | State |
|---|---|
| Spike 2 result and variant A or B | done: B |
| Spike 3 result (approvals) | done |
| Morning routine | decided: tool with "since" filter, routine runs in the assistant |
| Approval by IT security / ServiceNow platform team | open |
| Approval window: "Always allow this item" | decided: no; rules only in the Manager |
| `snow_find_user` permission | decided: own setting "People lookup", default Allowed |
| Session data never in log or cache | to prove by test |
| Container variables of complex items (onboarding) | not read yet |
| Test question | decided: "Do I have pending approvals in ServiceNow?" |
| Portal path of the instance for links | `sp` worked in spike 1; check |

## 15 Plan

1. ✓ Spikes 2 and 3: variant B, approvals tool confirmed.
2. ✓ Repository frame (`setup-repository`); ✓ decisions above. Still open: approval by IT security, container variables, portal path, delegation direction.
3. OpenSpec feature changes in this order: session service and Edge lifecycle; catalog read and search; permissions and approval window; ordering and requests; approvals; MCP client page; release and packaging.
4. Implementation, manual, deck, release 0.1.0.
