## Why

The user shall see what an assistant did through Snow MCP: every tool call with its rule and its result
(Allowed, asked, denied, timed out), as in the other MCP servers (docs/planning.md, "Frame taken over from the
other servers"; "Open in ServiceNow": item and REQ number as links in the log). Today the server writes one text
line per call to `server-yyyyMMdd.log`, which only a text editor shows. There is no Manager page, no retention
and no export.

## What Changes

- New Manager page `Log` (navigation after `Catalog & permissions`): tool calls of the last 30 days newest first
  with `Time`, `Client`, `Tool`, `Result`, `Rule`, `Duration`; result filter, search (tool, client, REQ number,
  `sys_id`), `Export` to CSV, live update within 2 seconds while the page is shown, a details panel for the
  selected call with item and request links to ServiceNow, and a privacy note.
- **BREAKING (log file format)**: the tool call log becomes one JSON object per line in
  `calls-yyyyMMdd.jsonl` (UTC date) instead of text lines in `server-yyyyMMdd.log`. Fields: `time`, `tool`,
  `client`, `result` (`ok`, `ordered`, `denied`, `timed out`, `blocked`, `refused`, `error`), `error`, `results`,
  `ms` and, where set, `sys_id`, `rule`, `asked`, `request`, `request_sys_id`. Still no arguments, search terms,
  form values, people, approvals or session values. Nothing was released yet, so no old files need to be read.
- Writes from several server processes no longer lose or mix lines (exclusive append with retry).
- Retention: log files older than 30 days are deleted by `snow-mcp.exe --stdio` at start and by the Manager at
  start and once a day.
- No approval panel on the page: approvals stay in their own windows (`order-approval`); the page shows the
  outcome once the call ends.

## Capabilities

### New Capabilities
- `tool-call-log`: the record of each tool call (file, fields, result values, privacy, parallel writers,
  retention).
- `log-page`: the Manager page "Log" (list, filter, search, details with links, export, live update, privacy
  note).

### Modified Capabilities
- `catalog-read`: requirement "Tool call log" removed; it moves to `tool-call-log`.
- `catalog-ordering`: requirement "Orders logged" names the record fields instead of a text outcome.
- `manager-shell`: requirement "Main window" lists the navigation in its final order with `Log` after
  `Catalog & permissions`.

## Impact

- `SnowMcp.Core`: `Tools/ToolLog.cs` (record, JSON line writer, reader, retention, CSV export),
  `Tools/ToolExecutor.cs` and `Tools/ToolDefinition.cs` (structured log fields instead of `LogDetail`),
  `Tools/OrderTools.cs` (sets result, `asked`, request number and `sys_id`). `System.Text.Json` only; no new
  packages.
- `SnowMcp.Server`: `StdioServer.cs` runs the retention at start.
- `SnowMcp.Manager.Core`: new `ViewModels/LogPageViewModel.cs`, `LogRow`, a file dialog interface for Export;
  `MainViewModel` gets the `Log` entry and page switching.
- `SnowMcp.Manager`: new `Views/LogView.xaml`, `MainWindow.xaml` (data template, nav icon), `App.xaml.cs`
  (composition, retention timer), `Themes/Theme.xaml` (pill colours if missing).
- Tests: `CatalogServerTests`, `OrderToolTests` (`Form_values_never_logged`), `CatalogTestSupport.ListToolLog`
  and the tests that read `ListToolLog` move to the new record; new `ToolLogTests`, `LogPageTests`.
- Docs: `docs/development.md` (log file and format), `docs/planning.md` (status), `CLAUDE.md` layout row of
  `SnowMcp.Manager` (pages).
