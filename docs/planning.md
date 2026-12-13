# Planning

Snow MCP follows the same frame as the other MCP servers (AzDO, SonarQube, Polarion): .NET, Windows only, WPF Manager in the tray, Velopack plus ZIP, self-signed code signing, English only, OpenSpec, same pipelines, repo hardening, manual and README style.

## Order

| Step | Content | Depends on |
|---|---|---|
| **1** | **Spike 2: session outside the browser** ([docs/spikes/02-session-outside-browser.md](spikes/02-session-outside-browser.md)) | – |
| 2 | Architecture decision from the spike result (stdio only, or stdio plus pipe service) | 1 |
| 3 | Concept document: finish the draft (architecture, open points) | 2 |
| 4 | OpenSpec, pipelines, docs as in AzDO MCP; client page copied 1:1 from AzDO-mcp #7 | 3 |
| 5 | Implementation | 4 |

Concept (draft, all decisions and open points): [docs/concept/snow-mcp-concept.md](concept/snow-mcp-concept.md).

Spike 1 (browser session reaches the REST APIs) is done: [docs/spikes/01-browser-session-access.md](spikes/01-browser-session-access.md).

## Decided

### Sign-in
- Fully automatic from the user's Edge session. No sign-in dialog, no copying of cookies or tokens.
- The window is shown only if the company sign-in asks for confirmation (MFA).
- The sign-in building block is taken over from the intranet scraper, not rebuilt.

### Architecture (pending spike 2)
- Default: plain stdio like the other servers. The first client fetches the session from Edge and stores it in the Windows Credential Manager; further clients reuse it. One Edge, one sign-in, at most one MFA prompt.
- Fallback, only if the session is bound to the browser: a central service on a named pipe that sends all calls through one Edge. The stdio adapter starts and checks the service itself (lesson from the intranet scraper, whose service was not listening on its pipe).

### Catalog
- After the instance URL is set, the Manager loads catalogs and categories only.
- Items load when a category is expanded, page by page (e.g. 50).
- Loaded items go into a local cache; "Refresh" reloads.
- Search runs server-side in ServiceNow (catalog search API), so it also finds items never loaded. Available in the Manager and as a tool for the assistant. Hits are added to the cache.
- Designed for very large catalogs: the full catalog is never loaded.

### Permissions
Names as in the other servers: Allowed, Ask, Blocked. Ask: confirmation with a 2-minute timeout.

| Action | Default | Settable on | Notes |
|---|---|---|---|
| Read (search, details) | Allowed | catalog, category, item | Blocked = item is invisible to the assistant, also in search |
| Order | Blocked | category: up to Ask; item: Ask or Allowed | Allowed only per item, so a whole category can never be ordered without confirmation |

- Inheritance: catalog → category → item. An item without its own setting takes its category's, also when it is new.
- Item in several categories: the strictest rule wins.
- Read Blocked also blocks ordering.

### MCP client page
Copied 1:1 from AzDO MCP (state of AzDO-mcp #7), code and OpenSpec spec only renamed: three cards (Claude, GitHub Copilot, OpenCode) with CLI | Desktop toggle, OpenCode Windows | WSL, folded setup prompt and test question per side, comment-preserving JSON editor, timestamped backup, "Added"/"Not added", no "Remove entry". Prompts contain no instance URL and no session data.

Proposed test question: "Which catalog items can I order?" (not yet confirmed).

### UI design
Design canvas: [Snow MCP Manager – UI](https://claude.ai/artifact/HZcEH5N6RgVjuKmoGze9g4) (private link, owner only). Screens: Catalog & permissions, Connection & sign-in, Approval window (Ask), Tray menu. Look and navigation as in DTrack MCP Manager; the MCP clients page is not drawn because it is copied from AzDO MCP.

Tray icon: petrol rounded square with a snowflake and a mint dot, so it differs from the other servers in the tray.

### Frame taken over from the other servers
- Installation per user without admin rights (Velopack) plus ZIP; update source and footer "Update available" as in AzDO MCP.
- Program folder `%LOCALAPPDATA%\SnowMcp\`, data folder `%LOCALAPPDATA%\SnowMcpData\` (log, cache), settings in `%APPDATA%\SnowMcp\`, as decided for Outlook MCP (decision 0020 there).
- Log page with every tool call, its rule and the result (Allowed, asked, denied, timed out).
- Self-signed code signing, repo hardening, CI checks, manual in the release output, README from the user's view, "Getting started" deck in the family look.

## MCP tools (draft)

| Tool | Purpose | Permission |
|---|---|---|
| `snow_search_items` | Search catalog items in ServiceNow | Read |
| `snow_list_categories` | Catalogs and categories, items of one category page by page | Read |
| `snow_get_item` | Item details and form variables (incl. choice values) | Read |
| `snow_find_user` | Resolve a person for reference variables (`sys_user`) | Read |
| `snow_order_item` | Order an item with its variables (`order_now`) | Order |
| `snow_get_request` | Status of an own request (REQ / RITM, approvals) | Read |
| `snow_list_my_requests` | Own open requests | Read |

Not planned: cancelling, incidents, changes, anything outside the service catalog.

## Open

| Topic | Needed for | State |
|---|---|---|
| Spike 2 result and architecture decision | Concept, OpenSpec | open, step 1 |
| Approval by IT security / ServiceNow platform team | Release | open |
| Approval window: keep "Always allow this item" (sets Order = Allowed on the item) or set rules only in the Manager | UI, spec | open |
| Test question for the client page | Client page | proposed |
| `snow_find_user`: own permission, or under Read | Permissions | open |
| Container variables of complex items (e.g. onboarding) | `snow_get_item`, `snow_order_item` | not read in spike 1 |
| Ordering on behalf of others (`requested_for`) shown and allowed separately | Order rule, approval window | open |
| Cancelling a request | – | not planned, not tested |
| Session data: proof that cookies/token never reach log or cache | Security | to test in implementation |
