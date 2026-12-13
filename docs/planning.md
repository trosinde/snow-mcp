# Planning

Snow MCP follows the same frame as the other MCP servers (AzDO, SonarQube, Polarion): .NET, Windows only, WPF Manager in the tray, Velopack plus ZIP, self-signed code signing, English only, OpenSpec, same pipelines, repo hardening, manual and README style.

## Order

| Step | Content | Depends on |
|---|---|---|
| **1** | **Spike 2: session outside the browser** ([docs/spikes/02-session-outside-browser.md](spikes/02-session-outside-browser.md)) | – |
| 2 | Architecture decision from the spike result (stdio only, or stdio plus pipe service) | 1 |
| 3 | Concept document, same structure as Polarion | 2 |
| 4 | OpenSpec, pipelines, docs as in AzDO MCP; client page copied 1:1 from AzDO-mcp #7 | 3 |
| 5 | Implementation | 4 |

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

## Open
- Spike 2 result and the architecture decision.
- Approval of the approach by IT security / the ServiceNow platform team.
- Cancelling a request (not tested).
- Variables of complex items (e.g. onboarding with container variables).
