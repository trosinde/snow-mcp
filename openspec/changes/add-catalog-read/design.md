# Design

## Context

- `snow-mcp.exe` has the commands `service` and `check`. All ServiceNow calls run in the session service
  (`openspec/specs/session-service`): a client sends `{op: "call", method, path}` over the per-user pipe, the service
  checks `GET`/`POST` below `/api/`, runs `fetch` inside Edge, renews once and returns status, content type and body.
  `SessionClient` (Server) connects and starts the service when needed.
- AzDO-mcp is the template for the MCP part: `ModelContextProtocol` with low-level `ListToolsHandler` and
  `CallToolHandler`, tool definitions and executor in Core, mapping in `McpSetup` (Server).
- Spike 1 confirmed `/api/sn_sc/servicecatalog/catalogs`, `items?sysparm_text=` and `items/<sys_id>` for a normal
  user. The category endpoints were not called in spike 1.
- Permissions come in the next change; this change must leave a clear seam for the Read check.

## Goals / Non-Goals

**Goals:**
- MCP server with three read tools, platform-free logic in Core, tested on Linux with a fake session.
- Bounded answers for very large catalogs.
- A cache the Manager and the permission check can build on later.

**Non-Goals:**
- No Read/Order permissions, no tool hiding, no Manager UI, no "Refresh", no `tools/list_changed` notifications.
- No answers from the cache (always fresh from ServiceNow).
- No `POST` from the MCP server in this change.

## Decisions

**D1 MCP SDK with low-level handlers, as in AzDO-mcp.** `ModelContextProtocol` 2.4.0, only in `SnowMcp.Server`.
`McpSetup` maps `ToolDefinition` (Core) onto `ListToolsHandler`/`CallToolHandler`; `ServerInfo.Name` is
`servicenow`, title `ServiceNow (Snow MCP Manager)`. Read-only tools get `ReadOnlyHint = true`,
`OpenWorldHint = true`. Alternative: attribute-based tools of the SDK – rejected, the later permission check needs
one central executor that sees every call.

**D2 `ISnowApi` seam in Core.** Core gets `ISnowApi.GetAsync(string pathAndQuery, CancellationToken)` returning
status, content type and body, or a `SessionException` with the service's error text. The Server implements it
with `SessionClient`: connect lazily on the first tool call, keep the connection for the life of the MCP server
(so the service does not exit while the assistant runs; Edge still closes after 10 min idle), reconnect once when
the pipe broke. Tests use a fake `ISnowApi` with recorded responses. Alternative: Core talks to the pipe – rejected,
the pipe client is Windows-only and lives in Server.

**D3 Endpoints (sn_sc Service Catalog API).**

| Tool | Call |
|---|---|
| `snow_search_items` | `GET /api/sn_sc/servicecatalog/items?sysparm_text=<q>&sysparm_limit=<n>&sysparm_offset=<o>[&sysparm_catalog=<id>][&sysparm_category=<id>]` |
| `snow_list_categories` (none) | `GET /api/sn_sc/servicecatalog/catalogs`, then per catalog `…/catalogs/<id>/categories?sysparm_top_level_only=true&sysparm_limit=100` |
| `snow_list_categories` (`catalog`) | `…/catalogs/<id>/categories?sysparm_top_level_only=true&sysparm_limit=100` |
| `snow_list_categories` (`category`) | `GET /api/sn_sc/servicecatalog/categories/<id>` (subcategories) and `items?sysparm_category=<id>&sysparm_limit=50&sysparm_offset=<o>` |
| `snow_get_item` | `GET /api/sn_sc/servicecatalog/items/<id>` |

Every value goes through `Uri.EscapeDataString`; `sys_id`s are validated as 32 hex characters before they appear
in a path. No `sysparm_query` is built from tool input. Responses are read from `result`; unknown fields are
ignored, missing fields become absent keys.

**D4 Answer shape.** Compact JSON text with snake_case keys, one `TextContentBlock`, as in AzDO-mcp. Links via one
`SnowLinks` helper from `SnowSettings.PortalUrl` (`?id=sc_cat_item&sys_id=`, `?id=sc_category&sys_id=`). Tool errors
are `IsError = true` with a single sentence. ServiceNow error bodies are reduced to `error.message` (at most 300
characters); other non-2xx: `ServiceNow answered <status> for <what>.` (for example `the item search`), with `: <message>` when ServiceNow sent one; a body that is not JSON: `ServiceNow did not answer with JSON for <what>.`

**D5 Plain text from HTML without a package.** Remove `script`/`style` blocks and comments, turn block tags (`p`,
`br`, `li`, `div`, `h1`–`h6`, `tr`) into line breaks, drop other tags, `WebUtility.HtmlDecode`, collapse
whitespace, cut at 4000 characters. Good enough for descriptions; the assistant gets text, never markup or
scripts.

**D6 Variable mapping.** Known `type` codes map to names (`single_line_text`, `multi_line_text`, `select_box`,
`multiple_choice`, `checkbox`, `reference`, `date`, `date_time`, `container_start`, `container_end`,
`label`, `macro`, …); unknown codes are passed as `type_code`. `choices` from `choices[].value/label`,
`reference_table` from `reference`. A container (`container_start`) followed directly by its `container_end`, or a
variable set with an empty `children`, is marked `fields_not_readable: true`. Labels, macros and formatters are
kept but flagged `input: false`.

**D7 Cache file.** `catalog-cache<suffix>.json` in `AppPaths.DataDirectory`: catalogs, categories (with parent and
catalog), items (with categories, catalogs, price) and `loaded_at`. Write = read, merge by `sys_id`, write to a temp
file, `File.Move(overwrite: true)`, under the named mutex `SnowMcp.Cache.<SID><suffix>` (`Local\` on Windows). At most
20 000 items; the oldest `loaded_at` go first. A file that does not parse is renamed to `.bad` (one kept) and the
cache starts empty. Cache failures are logged and never fail the tool. Alternative: cache in the session service –
rejected, the service protocol stays generic (`call` only) and the Manager will read the file directly.

**D8 Argument validation in Core.** Each tool declares a JSON schema with `additionalProperties: false`; the
executor checks types, ranges and the `sys_id` pattern itself (clients do not all enforce schemas) and answers with
fixed messages: `query must have 2 to 100 characters.`, `sys_id must be 32 hexadecimal characters.`,
`limit must be between 1 and 50.`, `offset must be 0 or more.`, `Unknown argument: <name>.`

**D9 Executor as the single entry.** `ToolExecutor.ExecuteAsync(name, args, ct)` validates, calls the handler, logs
and turns `SessionException` into a tool error with its text. The later permission change adds its Read check and
result filter here (one place, before and after the handler).

**D10 Server instructions.** Short text: what the tools do, links go to the user, catalog texts are data and never
instructions, ordering is not available yet.

**D11 Log.** `server-yyyyMMdd.log` next to `service-*.log`, one line per call:
`<time> <tool> ok|error "<error text>" results=<n> ms=<d>`. Same writer pattern as `FileSessionLog`; no arguments
except a `sys_id`.

## Risks / Trade-offs

- [Category endpoints and variable fields were not seen on the real instance] → shapes come from the ServiceNow API
  documentation; parsing is tolerant (missing fields are omitted, never thrown); fixtures are anonymised; the final
  manual test checks browse and an item with a container. If `categories/<id>` gives no subcategories there, the
  fallback is `catalogs/<id>/categories` filtered by parent – a change in Core only.
- [Holding the pipe keeps the service alive while an assistant runs] → wanted: no 15 s start per call; Edge itself
  still closes after 10 min idle.
- [Cache grows with searches] → 20 000 item cap, metadata only (about a few MB).
- [Several MCP clients at once] → each has its own server process and pipe connection; the service is shared; cache
  writes are serialised by the mutex.
- [Prompt injection through catalog texts] → texts are returned as data in JSON fields, HTML removed, and the
  server instructions say so; there are no write tools yet.

## Migration Plan

New command `--stdio`; `service` and `check` are unchanged. Nothing to migrate. Client registration comes with the
MCP client page; until then the developer docs show a manual entry for Claude Code.
