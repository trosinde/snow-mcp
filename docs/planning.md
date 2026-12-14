# Planning

This document is the source of truth. The concept ([docs/concept/snow-mcp-concept.md](concept/snow-mcp-concept.md)) and pull requests are derived from it; on any conflict, this document wins.

## Goal and scope
An AI assistant (Claude Code, GitHub Copilot, OpenCode) can search the ServiceNow service catalog, read item forms, order items, follow own requests and list the approvals waiting for the user – with the user's company sign-in, no API key, no OAuth client. Typical uses: software licences, onboarding, access requests.

Not planned: cancelling or changing requests, approving or rejecting through the MCP (only listing), incidents, changes, anything outside the service catalog.

## Frame

Snow MCP follows the same frame as the other MCP servers (AzDO, SonarQube, Polarion): .NET, Windows only, WPF Manager in the tray, Velopack plus ZIP, self-signed code signing, English only, OpenSpec, same pipelines, repo hardening, manual and README style.

## Order

| Step | Content | Depends on |
|---|---|---|
| 1 ✓ | Spike 2: session outside the browser ([docs/spikes/02-session-outside-browser.md](spikes/02-session-outside-browser.md)) – done | – |
| 1 ✓ | Spike 3: my pending approvals ([docs/spikes/03-pending-approvals.md](spikes/03-pending-approvals.md)) – done | – |
| 1 ✓ | Repository frame: OpenSpec change `setup-repository` – done (PRs #2–#4, setup applied, signing certificate in `build/signing/SnowMcp.cer`, change archived) | – |
| 2 ✓ | Architecture decision from spike 2 (done: pipe service); approvals tool from spike 3 (done) | 1 |
| 3 ✓ | Concept document: architecture and open points decided (PR #5) | 2 |
| **4** | **Feature changes in OpenSpec** – pipe service and Edge lifecycle done (`add-session-service`, PR #7); catalog read and search done (`add-catalog-read`, PR #10, MCP server `--stdio`); permissions, approval window and Manager shell done (`add-catalog-permissions`, PR #13); ordering, own requests and people lookup done (`add-ordering-and-requests`, PR #16); approvals tool (`add-pending-approvals`); Connection page with forget session (`add-connection-page`, PR #28); Log page and JSON-line tool call log implemented (`add-log-page`, PR #27, final manual test pending); MCP clients page copied 1:1 from AzDO-mcp #7 (`add-client-setup`, PR #26); release and packaging done (`add-packaging`); tray aligned with the MCP family (`align-tray`) | 3 + repository frame |
| 5 | Implementation | 4 |

Names: repo `trosinde/snow-mcp`, server `snow-mcp.exe`, Manager `SnowMcp.Manager.exe`, MCP server name `servicenow`.

Spike 1 (browser session reaches the REST APIs) is done: [docs/spikes/01-browser-session-access.md](spikes/01-browser-session-access.md).

## Decided

### Tray (14.12.2026)
- Tray icon and menu as in every MCP server of the family (reference SonarQube MCP): four icon states, click opens the menu, double-click the window.
- Snow-specific entries: the instance with its sign-in state, "ServiceNow approvals (N) ↗" (own and delegated, read hourly, link to the portal's approval list), "Sign in again".
- "Stop all server instances" is built for Snow too: a marker file in the data folder, checked by every server at each call.
- "Start with Windows", on after setup; without a running Manager every "Ask" order fails.

### Sign-in
- Fully automatic from the user's Edge session. No sign-in dialog, no copying of cookies or tokens.
- The window is shown only if the company sign-in asks for confirmation (MFA).
- The sign-in building block is taken over from the intranet scraper, not rebuilt.
- Expired session (redirect, 401, HTML instead of JSON): renewed silently, the call is repeated once.
- Built so it can later be swapped for an official OAuth client.

### Architecture
Decided by [spike 2](spikes/02-session-outside-browser.md): the session is bound to the browser, so plain stdio with a stored session does not work.
- A central service on a named pipe sends all calls as `fetch` through one Edge. The stdio adapter starts and checks the service itself (lesson from the intranet scraper, whose service was not listening on its pipe).
- **No Edge process may be left running.** The service owns exactly one hidden Edge with its own profile folder and must: start it with a tracked process handle (Windows Job Object, kill on close); close it when idle (e.g. 10 min, restart on next call); close it when the last adapter disconnects, on service exit and on crash; on start, kill orphaned Edge processes that use its profile folder (command-line match) before launching a new one; show a clear status and offer "Stop Edge" in the Manager. Verified by a test: after shutdown no `msedge.exe` with the service's profile folder is left.

### Catalog
- After the instance URL is set, the Manager loads catalogs and categories only.
- Items load when a category is expanded, page by page (e.g. 50).
- Loaded items go into a local cache; "Refresh" reloads.
- Search runs server-side in ServiceNow (catalog search API), so it also finds items never loaded. Available in the Manager and as a tool for the assistant. Hits are added to the cache.
- Designed for very large catalogs: the full catalog is never loaded.
- Item details and form variables load on demand.
- Items with Read blocked are removed from search results before the assistant sees them.

### Open in ServiceNow
- Every item and category name in the Manager is a link that opens it in ServiceNow in the default browser: item `https://<instance>/<portal>?id=sc_cat_item&sys_id=<sys_id>`, category `…?id=sc_category&sys_id=<sys_id>`. Portal path is a setting on the Connection page, default `sp`.
- Also in the approval window (item name) and in the log (item and REQ number; request `…?id=ticket&table=sc_request&sys_id=<sys_id>`).
- Tool answers carry the same `url` per item and request, so the assistant can hand the link to the user.

### Permissions
Names as in the other servers: Allowed, Ask, Blocked. Ask: confirmation with a 2-minute timeout.

| Action | Default | Settable on | Notes |
|---|---|---|---|
| Read (search, details, status) | Allowed | catalog, category, item | Blocked = item is invisible to the assistant, also in search |
| Order | Blocked | category: up to Ask; item: Ask or Allowed | Allowed only per item, so a whole category can never be ordered without confirmation |

- Inheritance: catalog → category → item. An item without its own setting takes its category's, also when it is new.
- Item in several categories: the strictest rule wins.
- Read Blocked also blocks ordering.
- The approval window (Ask) only allows or denies this one call; no "Always allow this item". Rules change only on the Catalog & permissions page (decided 2026-12-13).
- People lookup (`snow_find_user`, `sys_user`): own setting, Allowed / Blocked, default Allowed; read-only, so no Ask (decided 2026-12-13).

### Ordering
1. The assistant calls `snow_order_item` with item and variables.
2. The server checks Read and Order and validates mandatory variables.
3. Allowed → order. Ask → approval window (item with link, path, rule, form values, price, who it is for, countdown). Blocked → refused with the reason.
4. Answer: REQ number, request `sys_id` and link. Approvals inside ServiceNow still apply.
5. Every call goes to the log.

### Approvals
Confirmed by [spike 3](spikes/03-pending-approvals.md).
- The server lists the approvals waiting for the user in ServiceNow (`sysapproval_approver`, state requested), including approvals delegated to the user: query `approver IN (me, delegators)` with the delegators from `sys_user_delegate`.
- Details of catalog approvals from the raw `document_id` (`sc_req_item`, second call without display values), variables from `sc_item_option_mtom`.
- Link: `https://<instance>/<portal>?id=approval&table=sysapproval_approver&sys_id=<sys_id>` (shows Approve and Reject).
- Per entry: what is to be approved (item, for whom, opened by, short description, price, form values where readable), age, due date, link that opens the approval in ServiceNow.
- Purpose: a morning routine of the assistant presents all pending approvals. Approving and rejecting stay in ServiceNow.
- Morning routine: Snow MCP provides only the tool with a filter "since"; the routine itself (prompt or scheduled task) runs in the assistant. No scheduler and no notification in the Manager.
- Permission: own setting "Approvals" (Allowed / Blocked), default Allowed; read-only, so no Ask.

### MCP client page
Copied 1:1 from AzDO MCP (state of AzDO-mcp #7), code and OpenSpec spec only renamed: three cards (Claude, GitHub Copilot, OpenCode) with CLI | Desktop toggle, OpenCode Windows | WSL, folded setup prompt and test question per side, comment-preserving JSON editor, timestamped backup, "Added"/"Not added", no "Remove entry". Prompts contain no instance URL and no session data.

Test question: "Do I have pending approvals in ServiceNow?" (decided 2026-12-13; read-only, short answer).

Owner decisions 2026-12-14:
- VS Code workspace `.vscode/mcp.json` is written only into folders inside `%USERPROFILE%`; any other folder gets the dialog "Not added" ("The workspace folder must be inside your user profile. Copy the entry instead.").
- Installed program path `%LOCALAPPDATA%\SnowMcp\current\snow-mcp.exe` (the portable path while not installed); the packaging change must keep this folder.

### UI design
Design canvas: [Snow MCP Manager – UI](https://claude.ai/artifact/HZcEH5N6RgVjuKmoGze9g4) (private link, owner only). Screens: Catalog & permissions, Connection & sign-in, Approval window (Ask), Tray menu. Look and navigation as in DTrack MCP Manager; the MCP clients page is not drawn because it is copied from AzDO MCP.

Tray icon: petrol rounded square with a snowflake and a mint dot, so it differs from the other servers in the tray.

### Frame taken over from the other servers
- Installation per user without admin rights (Velopack) plus ZIP; update source and footer "Update available" as in AzDO MCP. Status: implemented in `add-packaging` (`build/Build-Release.ps1`, release workflow on tag `v*.*.*`, update source in `%APPDATA%\SnowMcp\update.json`); released v0.1.0 and v0.1.1 (2026-12-14); the user manual (`add-user-docs`) ships since v0.1.1.
- Program folder `%LOCALAPPDATA%\SnowMcp\`, data folder `%LOCALAPPDATA%\SnowMcpData\` (log, cache), settings in `%APPDATA%\SnowMcp\`, as decided for Outlook MCP (decision 0020 there).
- Log page with every tool call, its rule and the result (Allowed, asked, denied, timed out).
- Log page (`add-log-page`, owner decisions 2026-12-14): the item name is shown only in the call details, not as a
  list column; retention is fixed at 30 days with no setting; the Log change does not change the start page
  ("Catalog & permissions"; Connection while no instance is set).
- Self-signed code signing, repo hardening, CI checks, manual in the release output, README from the user's view, "Getting started" deck in the family look.
- Session (cookies, token): cookies only in the Edge profile of the session service (`%LOCALAPPDATA%\SnowMcpData\EdgeProfile`), the token only inside Edge; "Sign out & forget session" on the Connection page deletes the profile (decided 2026-12-14).
- Connection page (`add-connection-page`, owner decisions 2026-12-14): the user's display name is shown on the page after a test (memory only, never logged or written); a change of the instance host empties the catalog cache automatically, permission rules stay; the session service's `forgetSession` request deletes its Edge profile.

### Security
- Session values are treated like a password: never in log, cache, settings, tool answers or error messages.
- Orders appear in ServiceNow as the user's own actions; approval by IT security and the ServiceNow platform team before release.
- Tool input is data, never instructions; free-text variables are passed as values only.

### Tests
- Unit tests: permission resolution (inheritance, several categories, Read blocks Order), variable validation, cache paging, link building.
- Contract tests against recorded, anonymised ServiceNow responses.
- Check that no log or cache file contains cookie or token values.
- Manual test on the company laptop, once at the end after all feature changes (owner decision 2026-12-13):
  - Session service: settings with the real instance, `snow-mcp.exe check` prints `Connected to <host>.`, note whether a window appeared (MFA, off-screen sign-in), Edge gone 30 s after the check, session still valid after 1 h; results in `docs/spikes/02-session-outside-browser.md` (no instance names).
  - Owner reads the "Session service" section in `docs/development.md` and the `CLAUDE.md` layout.
  - Owner reads the "MCP server" section in `docs/development.md`.
  - Owner reads the "Permissions and approvals" section in `docs/development.md`.
  - Permissions: set rules on the real catalog in the Manager page "Catalog & permissions", search no longer returns a Read-blocked item; `snow-mcp.exe approval-demo` with `Order` and with `Deny`; look of the main and approval windows; a second Manager start only shows the window.
  - Catalog on the real instance: `snow_list_categories` shows subcategories (endpoint `categories/<sys_id>` was never called before), an item with a container shows `fields_not_readable` or its fields, links open in the portal.
  - Ordering on the real instance: one order with Ask and `Order` (REQ number and link returned, request visible in ServiceNow), one denied, one refused by the default rule; `snow_get_request` by REQ and by RITM number (the dot-walked "me" filter on `sc_req_item`), `snow_list_my_requests`, `snow_find_user` for a colleague; whether `order_now` needs `sysparm_requested_for` when the form has no "Requested for".
  - Approvals on the real instance: `snow_list_my_approvals` with one own and one delegated approval (checks the direction of `sys_user_delegate`: the user is `delegate`), item details and form values shown, `since` with today's date (checks that `sys_created_on` literals compare in UTC), the link opens the approval with Approve and Reject.
  - Connection page: connect to the real instance from the page (comments in `settings.json` kept), `Test connection` shows the user's name (`user_display_name` present), `Sign in again`, `Sign out & forget session` (profile folder gone, next call signs in, note whether the MFA window appeared), pill while the confirmation window is shown.
  - Log page shows the order, the denied and the timed-out call with rule; REQ link opens.
  - Tray (`align-tray`): icon states (signed in, waiting for confirmation, open approval window, stopped), menu click and double-click, "ServiceNow approvals (N)" matches the portal and the link opens the approval list (`?id=approvals`), "Stop all server instances" denies a call, "Start with Windows" after setup and after a Windows restart.
  - MCP clients page: one client per tool set up from the page (Claude Desktop or Claude Code, Copilot CLI or VS Code, OpenCode): backup file next to the client file, dialog "Added", status "set up"; after the client restart the test question "Do I have pending approvals in ServiceNow?" is answered. Look of the three cards, CLI | Desktop toggle, Windows | WSL, "Show prompt"/"Hide prompt", "Copy prompt". Owner reads the "MCP clients" section in `docs/development.md`.
  - Installation and update: `SnowMcp-win-Setup.exe` of v0.1.1 installs without UAC to `%LOCALAPPDATA%\SnowMcp\current\` with Start menu "Snow MCP Manager"; the portable ZIP shows "Portable" in the footer; with `%APPDATA%\SnowMcp\update.json` = `{ "source": "github:trosinde/snow-mcp" }` the footer shows the update status, "Update now" applies the next release, no Edge or `snow-mcp.exe` is left running and clients reconnect.
  - Features: sign-in, search, read, open in ServiceNow, one approved order, pending approvals.

## MCP tools (draft)

| Tool | Purpose | Permission |
|---|---|---|
| `snow_search_items` | Search catalog items in ServiceNow | Read |
| `snow_list_categories` | Catalogs and categories, items of one category page by page | Read |
| `snow_get_item` | Item details and form variables (incl. choice values) | Read |
| `snow_find_user` | Resolve a person for reference variables (`sys_user`) | People lookup |
| `snow_order_item` | Order an item with its variables (`order_now`) | Order |
| `snow_get_request` | Status of an own request (REQ / RITM, approvals) | Read |
| `snow_list_my_requests` | Own open requests | Read |
| `snow_list_my_approvals` | Approvals waiting for me, with details and link; optional filter "since" | Approvals |

Not planned: cancelling, approving or rejecting, incidents, changes, anything else outside the service catalog.

Ordering decisions (`add-ordering-and-requests`, 2026-12-14): quantity 1, no cart, no attachments; masked (password)
variables are refused; ordering for another person only through the item's own "Requested for" variable.

## Open

| Topic | Needed for | State |
|---|---|---|
| Spike 2 result and architecture decision | Concept, OpenSpec | done: pipe service |
| Spike 3 result: approvals readable, details, delegations, link | `snow_list_my_approvals` | done: readable, details and link work; delegation direction in `sys_user_delegate` still to check |
| Approval by IT security / ServiceNow platform team | Release | open |
| Container variables of complex items (e.g. onboarding) | `snow_get_item`, `snow_order_item` | not read in spike 1 |
| Portal path of the instance (`sp` or other) for links | Open in ServiceNow | `sp` worked in spike 1; check on the instance |
| Cancelling a request | – | not planned, not tested |
| Session data: proof that cookies/token never reach log or cache | Security | to test in implementation |
