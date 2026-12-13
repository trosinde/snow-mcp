# Proposal

## Why

The session service (`add-session-service`) can run ServiceNow calls inside Edge, but no assistant can use them yet:
`snow-mcp.exe` has no MCP server. Reading and searching the catalog is the first thing every later tool needs
(permissions, ordering, approvals), and it is safe to ship first because it only reads.

## What Changes

- `snow-mcp.exe --stdio` runs the MCP server `servicenow` over stdio. It uses the NuGet package
  `ModelContextProtocol` 2.4.0 in `SnowMcp.Server` only, as in AzDO-mcp (owner OK on 2026-12-13).
- Three read-only tools: `snow_search_items`, `snow_list_categories`, `snow_get_item`. All ServiceNow calls go
  through the session service; the server never sees cookies or `g_ck`.
- Every item and category in a tool answer carries its `url` in the configured portal
  (`https://<instance>/<portal>?id=sc_cat_item&sys_id=<sys_id>`, `…?id=sc_category&sys_id=<sys_id>`).
- Large catalogs: categories and items are read page by page (50 per page); the full catalog is never loaded.
- A local catalog cache in `%LOCALAPPDATA%\SnowMcpData\` keeps catalogs, categories and items that were loaded or
  found, for the later Manager page and permission checks. It never holds session values or form variables.
- Tool calls are written to a metadata log (tool, result, duration); search terms and form contents are not logged.
- Not in this change: permissions (all reads are allowed until the permissions change), the Manager's catalog page,
  "Refresh", people lookup, ordering, requests, approvals.

## Capabilities

### New Capabilities
- `catalog-read`: the MCP server `servicenow` and its read-only catalog tools (search, browse, item details with
  form variables), links to ServiceNow, paging and the local catalog cache.

### Modified Capabilities
<!-- none: session-service requirements do not change -->

## Impact

- `src/SnowMcp.Server`: `--stdio` entry, MCP mapping, package reference `ModelContextProtocol`.
- `src/SnowMcp.Core`: catalog client over the session pipe abstraction, tool definitions and executor, response
  shaping, cache, links (platform-free, tested on Linux).
- `Directory.Packages.props`: `ModelContextProtocol` 2.4.0 (MIT; passes `build/check-licenses.py`).
- Docs: `docs/development.md` (MCP server, manual run), `CLAUDE.md` layout.
