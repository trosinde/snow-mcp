# Design

## Context

- The MCP server (`catalog-read`) has the three read tools. `ToolExecutor` is the single entry point and was left as
  the place for the Read check. The catalog cache already stores categories with `parent` and `catalog`.
- The session client (`SessionClient`, `IPipeConnector`, `ServiceStarter`, `SessionSnowApi`, `NamedPipeConnector`,
  `SessionPipe`) lives in `SnowMcp.Server`. The Manager needs the same path to ServiceNow.
- The Manager is a placeholder: `App` with a WinForms `NotifyIcon` and "Exit".
- Template: AzDO-mcp Manager (Theme, Mvvm, MainWindow with navigation, TrayIcon, TrayMenuWindow, ApprovalWindow,
  `ManagerHost` / `ManagerChannel`). Visual source: the Snow MCP design canvas (screens "Catalog & permissions" and
  "Approval window"), except "Always allow this item", which was dropped on 2026-12-13.

## Goals / Non-Goals

**Goals:**
- Rules and their resolution in Core, platform-free and fully unit-tested.
- Read enforced in all three tools, failing closed when the rule file is damaged or an item's place is unknown.
- A working approval path end to end, which `approval-demo` can trigger.
- A Manager frame that the next pages (Connection, Log, MCP clients, Settings) plug into.

**Non-Goals:**
- No `snow_order_item`; Order resolution and the approval gate are used only by `approval-demo` and tests here.
- No Overview, Connection, Log, MCP clients or Settings pages, no autostart, no updates, no pause.
- No live push of rule changes: servers re-read the file.

## Decisions

**D1 Session client to Core.** Move `IPipeConnector`, `IServiceStarter`, `SessionClient`, `SessionSnowApi`,
`NamedPipeConnector` and the pipe names to `SnowMcp.Core/Session` (Windows parts marked
`[SupportedOSPlatform("windows")]`, as the Edge code already is). `ServiceStarter` gets the path of `snow-mcp.exe`:
its own process in the server, `AppContext.BaseDirectory\snow-mcp.exe` in the Manager. `UserPipes` builds both pipe
names (`SnowMcp.Session.<SID><suffix>`, `SnowMcp.Manager.<SID><suffix>`) and creates server pipes with the existing
ACL (own SID allowed, network denied). Behaviour of the session service is unchanged.

**D2 Rule file.** `PermissionStore` reads `permissions.json` from the folder of `AppPaths.SettingsFile`, so
`SNOWMCP_SETTINGS` also redirects it. Format:
`{"version":1,"catalogs":{"<id>":{"read":"Blocked"}},"categories":{"<id>":{"read":"…","order":"…"}},"items":{…},"peopleLookup":"Allowed","approvals":"Allowed"}`.
The server reads it on each call, with the file's write time and length as the cache key. Invalid values are dropped
per entry; JSON that does not parse gives `PermissionsDamaged`, which blocks every tool (spec). Writing goes through
a temp file and `File.Move(overwrite)`, as for the catalog cache.

**D3 Resolver.** `PermissionResolver(settings, CatalogTree)` computes `Effective(read, order, reason)` per item:
1. For each category of the item, walk item → category → parent categories → catalog. Take the first level with a
   value, separately for Read and Order, and record the reason.
2. Combine the paths: Blocked over Ask over Allowed, and for Read Blocked over Allowed. The reason of the strictest
   path wins.
3. Read Blocked sets Order to Blocked, with the Read reason.

An Order of Allowed on a category becomes Ask. A cycle in the parents (bad data) stops the walk and counts as an
unknown place. Categories and catalogs resolve the same way, without the item step.

**D4 Catalog tree index.** `CatalogTree` is built per call from the cache file (categories with parent and catalog,
item categories) plus what the call itself loaded. An item hit whose category has no known chain up to a top-level
category triggers one `categories/<id>` load per unknown category per call; its answer goes into the cache. If the
place is still unknown and any category has Read Blocked, the item counts as Read Blocked (spec "Unknown place fails
closed"). Without any category Read rule nothing is hidden, so the normal case costs no extra call.

**D5 Enforcement in the executor.** Each handler returns typed results (catalogs, categories, items) before shaping
to JSON. `ToolExecutor` loads the rules, resolves and removes blocked entries. `snow_get_item` throws the existing
not-found text. Paging stays on the raw ServiceNow page. Tool listing filters by the tool settings, which affects no
tool yet.

**D6 Approval protocol.** JSON lines over the Manager pipe (the same framing as `SessionProtocol`, 8 MiB limit).
- Server → Manager: `register {client, pid, version}`, `approve-request {request}`, `approve-cancel {requestId}`.
- Manager → server: `approve-response {requestId, approved}`.
- Either side may send `show`, which a second Manager start uses (D9).

`ApprovalRequest` holds requestId, client, tool, item sys_id/name/url, catalog path, rule text, person, price, form
values (label, value), createdAt, expiresAt. No session value is ever part of it.

**D7 Server side: `ApprovalGate`.** `ApprovalGate.RequestAsync(request, ct)` connects lazily to the Manager pipe
(1 s connect timeout, no start of the Manager), registers once and waits for the answer until `expiresAt`. A timeout
sends `approve-cancel` and returns TimedOut. If the pipe breaks, the result is ManagerUnavailable, unless the request
was already answered. Outcome texts as in the spec. The timeout is 2 minutes; the `testing.approvalSeconds` setting
shortens it for automated tests only, and the text then names seconds.

**D8 Manager side: `ApprovalHost`** (Manager.Core, transport abstracted, in-memory tests).
- Accepts several servers and keeps pending requests per connection, so a lost connection closes their windows.
- Raises `Requested` and `Closed` for the UI and sends `approve-response`.
- The WPF `ApprovalWindow` is taken from AzDO-mcp in the canvas layout: non-activating, topmost, stacked bottom
  right, countdown "Denied in m:ss", link via `Process.Start` with `UseShellExecute`, Esc and close mean Deny.

**D9 Single instance.** Mutex `Local\SnowMcp.Manager.<SID><suffix>`. A second start connects to the Manager pipe,
sends `show` and exits with 0. The first Manager shows its main window on `show`.

**D10 Shell.**
- Copied from AzDO-mcp and renamed: `Themes/Theme.xaml` (colours from the canvas: petrol `#0B6E8A`, accent
  `#2F43C8`, Inter/Segoe UI), `Mvvm.cs` (ObservableObject, RelayCommand, AsyncCommand, IDispatcher), `MainWindow`
  with the navigation list.
- `TrayIcon`, a WinForms `NotifyIcon` with the icon drawn in code, as in AzDO-mcp.
- The navigation holds only "Catalog & permissions".
- Closing the window hides it.

**D11 Catalog page view model.** `CatalogPageViewModel` (Manager.Core) with a flat list of `CatalogRow`s (level,
indent, kind, title, url, counts, `ReadChoice`, `OrderChoice`, inherited flags, effective text).
- It loads through `CatalogClient` over `SessionSnowApi`, keeps a draft `PermissionSettings`, and resolves the
  effective values live with the same `PermissionResolver`.
- `Load 50 more` appends to the category. Search shows a separate hit list on top of the tree with the same columns.
- The filter is applied to the loaded rows, keeping the parents of matches.
- `Save` writes through `PermissionStore`, and `HasChanges` drives the leave prompt.
- Errors from the session (sign-in, no answer) appear as one line above the table.

**D12 Server wiring.** `CallToolHandler` passes `request.Server.ClientInfo?.Name` to the executor (used later for the
approval title and the log). `approval-demo` builds a sample `ApprovalRequest` with placeholder data, calls
`ApprovalGate` and prints the outcome.

## Risks / Trade-offs

- [The WPF views cannot run in CI] → the logic lives in view models and the host (Linux tests). Windows CI tests
  the processes: single instance, and `approval-demo` against a running Manager with `approvalSeconds` set (timeout
  path). Clicking `Order` and `Deny` is part of the final manual test.
- [The category parent chain is unknown for items never browsed] → one extra call per unknown category, and fail
  closed only when category Read rules exist.
- [Rules change while an approval window is open] → the order tool checks the rules again after approval (next
  change). Here only the demo uses the gate.
- [Several MCP clients at once] → every server has its own connection to the Manager, and windows stack.
- [Moving the session client] → pure move with its tests. `ServiceProcessTests` and `McpProcessTests` prove the
  server still works.

## Migration Plan

There is no existing user data. The Manager placeholder is replaced. `permissions.json` is created on the first save.
