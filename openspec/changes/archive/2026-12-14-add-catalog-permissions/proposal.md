# Proposal

## Why

The MCP server now reads the catalog for any assistant, without limits. Before any order tool exists, the user must
be able to decide what the assistant may see and what it may order, and the "Ask" rule needs its approval window.
The Manager is still an empty tray icon, so the rules have no place to be set yet.

## What Changes

- Permission rules in `%APPDATA%\SnowMcp\permissions.json`. **Read** (Allowed / Blocked) can be set on a catalog, a
  category or an item. **Order** (Blocked / Ask / Allowed) can be set on a category (up to Ask) or an item. The
  deepest level that is set applies, an item in several categories gets the strictest rule, and Read Blocked also
  blocks ordering. There are two tool settings, "People lookup" and "Approvals" (Allowed / Blocked, default Allowed).
- The MCP tools enforce Read: blocked catalogs, categories and items are removed from every answer. A blocked item
  reads as "not found". A damaged permissions file blocks every tool call (fail closed).
- Order resolution with its reason (for example "Ask, inherited from the category Software"), ready for
  `snow_order_item` in the next change.
- Approval path: the Manager hosts a per-user pipe. The server sends an order request and the Manager shows the
  approval window (item with link, catalog path, rule, ordered as, price, form values, countdown, "Deny", "Order").
  There is no "Always allow". With no answer the request is denied after 2 minutes. Without a Manager it is refused.
- `snow-mcp.exe approval-demo` sends a sample request with placeholder data to the Manager and prints the outcome.
  It is the test trigger until ordering exists.
- Manager frame taken over from AzDO-mcp: single instance, tray icon (petrol square, snowflake, mint dot) with
  "Open" and "Exit", main window with navigation, theme.
- Page "Catalog & permissions":
  - a tree catalog → category → item, loaded through the session service, 50 items at a time ("Load 50 more")
  - a server-side search and the "Show" filter
  - Read and Order per level, inherited values faded, an "Effective" column, names that open ServiceNow
  - cache figures, "Refresh" and "Save"
- The session client (pipe connector, service starter, `SessionClient`, `SessionSnowApi`) moves from Server to Core,
  so the Manager uses the same path.

## Capabilities

### New Capabilities
- `catalog-permissions`: the rule model, its file, resolution (inheritance, several categories, fail closed) and its
  enforcement in the MCP tools, plus the "People lookup" and "Approvals" settings.
- `order-approval`: the Manager pipe for approvals, the approval window, timeout and outcomes, and `approval-demo`.
- `manager-shell`: the Manager process (single instance, tray, main window, navigation).
- `catalog-permissions-page`: the "Catalog & permissions" page of the Manager.

### Modified Capabilities
<!-- none: catalog-read keeps its requirements; the Read filter is added by catalog-permissions -->

## Impact

- `src/SnowMcp.Core`:
  - `Permissions/`: model, store, resolver, tree index.
  - `Approval/`: protocol, server channel, request texts.
  - `Session/`: gets the moved client.
  - `Tools/`: the executor applies Read.
- `src/SnowMcp.Server`: `approval-demo`, uses the moved client, sends `clientInfo.name` to the executor.
- `src/SnowMcp.Manager.Core`: MVVM base, main and catalog view models, approval host (platform-free, tested on Linux).
- `src/SnowMcp.Manager`: WPF views, theme, tray, approval window (copied from AzDO-mcp and renamed).
- No new package.
- Docs: `docs/development.md`, `CLAUDE.md` layout.
