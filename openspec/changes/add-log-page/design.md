## Context

`FileToolLog` (`src/SnowMcp.Core/Tools/ToolLog.cs`) appends one text line per call to
`<data>/logs/server-yyyyMMdd.log`: `<time> <tool> ok|error "<text>" results=<n> [sys_id=…] [outcome="…"]
[rule="…"] [client="…"] ms=<n>`. `ToolExecutor` writes it once per call (also for refusals before the handler);
`OrderTools` sets `LogDetail` (`ordered REQ…`, `denied`, `timed out`, `no Manager`, `blocked`, `refused`,
`refused by ServiceNow`, `outcome unknown`) and `LogRule`. Writes are serialized only inside one process
(`Lock`); `File.AppendAllText` from a second process can fail with a sharing violation and the line is lost
silently. The session service writes its own `service-yyyyMMdd.log` in the same folder. Nothing deletes old files.

The Manager (`SnowMcp.Manager.Core`) has `MainViewModel` with one nav entry, `CatalogPageViewModel`, and simple
MVVM helpers (`ObservableObject`, `RelayCommand`, `AsyncCommand`). There is no dialog abstraction yet.
Template: AzDO-mcp `audit-log` spec, `LogViewModel`, `LogView.xaml`, `AuditLog` (JSON lines, CSV, `Cleanup`).

## Goals / Non-Goals

**Goals:** a "Log" page in the AzDO look that answers "what did the assistant do, under which rule, with what
result"; a record format the Manager reads without guessing; no lost lines with several server processes;
30-day retention; export for the user's own records.

**Non-Goals:** deciding approvals on the page; logging anything more private than today; a log of the session
service (`service-*.log` stays a text diagnostics file, only covered by retention); a search across file contents
older than 30 days; a notification or tray badge for new calls.

## Decisions

### D1 Switch to JSON lines (`calls-yyyyMMdd.jsonl`)
One `System.Text.Json` object per line, snake_case names, `null` fields left out except `client` and `error`:

```json
{"time":"2026-12-14T08:05:12.345Z","tool":"snow_order_item","client":"Claude Code","result":"ordered","error":null,"results":1,"ms":41230,"sys_id":"<item>","rule":"Ask, inherited from the category Software","asked":true,"request":"REQ0010001","request_sys_id":"<request>"}
```

Why not parse the text lines: the line grammar has no escaping (quotes are replaced by `'`, `key="…"` fields are
found by position), new fields (`asked`, `request_sys_id` for the request link) would make it worse, and the
outcome mixes result and REQ number in one string. JSON lines need no own parser, survive any error text and are
what AzDO does. Cost: the file name and format change and the `catalog-read` requirement moves to
`tool-call-log`. Nothing has been released, so there are no user files to migrate; old `server-*.log` files are
not read and fall to the retention. A new name (not `server-…log` with JSON content) avoids a day file with mixed
formats on the update day.

The file date stays UTC (as today) so all processes agree on the file; the page converts `time` to local time.

### D2 Record model and who fills it
`ToolCallRecord` (Core, `Tools/ToolLog.cs`): `Time`, `Tool`, `Client`, `Result` (`ToolResult` enum written as
`ok`/`ordered`/`denied`/`timed out`/`blocked`/`refused`/`error`), `Error`, `Results`, `Ms`, `SysId`, `Rule`,
`Asked`, `Request`, `RequestSysId`. `IToolLog.Write(ToolCallRecord)` replaces the positional `Write`.
`ToolInvocation` gets `LogResult`, `LogAsked`, `LogRequest`, `LogRequestSysId` instead of the string `LogDetail`;
`LogSysId` and `LogRule` stay. Mapping in `OrderTools`: rule/variable refusals and `OrderRefusedException` ->
`Refused`; Order Blocked -> `Blocked`; approval `Denied`/`TimedOut` -> `Denied`/`TimedOut`; Manager unavailable
and `OrderOutcomeUnknownException` -> `Error`; placed -> `Ordered` with number and `sys_id`. `ToolExecutor`: tool
setting Blocked -> `Blocked`; any other failure without a handler result -> `Error`; success without a result set
-> `Ok`. The error text is the tool's answer text, as today; no argument value enters the record (the people and
approval tools only set `Results`).

### D3 Several writers
Open with `FileMode.Append`, `FileAccess.Write`, `FileShare.Read | FileShare.Delete` (one writer at a time,
readers and retention allowed), write the whole UTF-8 line in one `Write`, close. On `IOException` (sharing
violation) retry up to 20 times with 25 ms pause, then give up silently (logging never breaks a call). No named
mutex: it is not needed with the exclusive share mode and behaves differently on Linux, where the tests run.
Test: two processes are not needed; two threads each with its own `FileToolLog` instance (no shared `Lock`) and
400 records prove the share-mode path.

### D4 Reader and live update
`ToolCallLogReader` (Core) reads `calls-*.jsonl` of the last 30 days with
`FileShare.ReadWrite | FileShare.Delete` and remembers per file the byte offset after the last complete line
(`\n`). `ReadNew()` returns only records appended since the last call; a line still being written (no `\n`) is
read next time; a line that is not valid JSON is skipped. A new day file is picked up by name. The page holds the
records in memory (30 days of calls are a few thousand lines).

`LogPageViewModel.Poll()` calls `ReadNew()`, inserts new rows at the top, re-applies filter and search and keeps
the selected record. The WPF view runs a `DispatcherTimer` of 1 s while the page is visible (`IsVisibleChanged`)
and calls `Poll()`; when hidden or the window is hidden, the timer stops, so nothing is read in the background.
The view model has no timer, so tests drive `Poll()` directly on Linux. A full reload happens when the page is
shown again (`Activate()`), to drop records older than 30 days.

`FileSystemWatcher` was not chosen: it misses events on some file systems and still needs the offset logic; a
1 s poll of a few small files is cheap.

### D5 No approval panel
AzDO shows pending approvals in a panel on the Log page because it has no separate window. Snow MCP already
shows every Ask request in its own window with countdown, stacked near the tray (`order-approval`), and the
tray `Exit` denies them. A second place to answer would need a shared state between `ApprovalHost` and the page,
risks two answers to one request and adds nothing. The record is written when the call ends, so the page shows
the outcome (`ordered … (asked)`, `denied (asked)`, `timed out (asked)`). The right column shows the call
details instead.

### D6 Columns, result text and details
Columns `Time`, `Client`, `Tool`, `Result`, `Rule`, `Duration`. `Time` includes the date because the list spans 30
days. Result pill text from `result` (+ `request`) and ` (asked)`; pill colours: `ok`/`ordered` green
(`AccentSoft`), `denied`/`timed out`/`blocked`/`refused` amber (`WarnFg`), `error` red (`ErrFg`/`ErrBg`).
Details: item name from `CatalogCache` snapshot (already in the Manager) by `sys_id`; link by tool:
`snow_get_request` -> `sys_id` is a request (request link), `snow_get_item`/`snow_order_item` -> item link,
order -> request link from `request_sys_id`. Links via `SnowLinks` with the current settings; no instance -> text.
Opening uses the existing `Browser.Open` of the Manager.

### D7 Export
`ToolCallCsv.Write(records, path)` in Core (pure, testable): semicolon, UTF-8 BOM, header
`Time;Client;Tool;Result;Rule;Duration (s);Item sys_id;Request`, formula prefix `'`, quoting of `;`, `"` and line
breaks (as AzDO `AuditLog.ExportCsv`). Time local `yyyy-MM-dd HH:mm:ss`. The file dialog goes through a new
`IFileDialogs.SaveFile(title, defaultName, filter)` in `SnowMcp.Manager.Core` (WPF implementation
`SaveFileDialog` in `SnowMcp.Manager`). The result line `<n> entries exported.` is a status text on the page, not
a message box.

### D8 Retention
`ToolLogRetention.Run(directory, today)` (Core) deletes files matching `(calls|server|service)-yyyyMMdd.*` whose
date is before `today - 30 days` (local date of the deleting process; one day of tolerance is acceptable);
`IOException` and `UnauthorizedAccessException` skip the file. Called by `StdioServer` at start (before the first
call, on a background task, not on stdout) and by the Manager at start and from a 24 h timer. The session service
does not run it: it is started by `--stdio`, which already does.

### D9 Navigation
`MainViewModel` gets `NavItem("log", "Log", "list")` after `Catalog & permissions`, and `Page` switches on
`Current.Key` (today it always returns the catalog page). The `Connection` and `MCP clients` changes are planned
in parallel and also edit `MainViewModel.NavItems`, `Page` and `MainWindow.xaml`; the `manager-shell` delta of
each names the full order so the last archived delta is right.

## Risks / Trade-offs

- [Breaking file format] -> no release yet; the owner's manual test logs from before are not shown. Documented in
  `docs/development.md`.
- [Error texts from ServiceNow in `error`] -> unchanged from today; they are the texts the assistant sees.
- [Retry gives up after ~0.5 s] -> a line can still be lost under extreme contention; acceptable, and the call
  itself never fails.
- [Clock in UTC file names vs. local retention date] -> files can live up to one day longer; harmless.
- [Merge conflicts with the sibling page changes] -> same files (`MainViewModel`, `MainWindow.xaml`,
  `App.xaml.cs`, `manager-shell` delta); merge order matters, see tasks 5.

## Migration Plan

Ship with the next build; no data migration. Rollback = previous build, which writes `server-*.log` again; the
new files are then ignored and fall to retention when the feature returns.

## Open Questions

None left. Decided by the owner on 2026-12-14 (recorded in `docs/planning.md`): the item name is shown only in the
details panel, not as a list column; retention is fixed at 30 days, no setting.

## Implementation notes

- D7: the file dialog is the existing `IDialogs.SaveFile` of the Manager groundwork (PR #25, WPF `WpfDialogs`), not a
  new `IFileDialogs`; links open through `IDialogs.OpenUrl`, so the view model tests check them on Linux.
- D3: on Windows the writer opens with `FileShare.Read | FileShare.Delete`. On other systems .NET maps share modes to
  advisory `flock` locks and only `FileShare.None` takes an exclusive one, so the writer uses `FileShare.None` there;
  this keeps the parallel-writer test meaningful on the Linux CI job. The reader treats an `IOException` as "read
  next time".
- D2: `asked` is set when the call went through the approval window (approved, denied, timed out). "Manager not
  running" resolves to Ask but shows no window, so it is logged as `error` without `asked`; this keeps the page filter
  `Asked` ("calls that opened an approval window") exact.
- D6: pill colours use the groundwork `Pill`/`StatusLevel` and the theme brushes `OkBg/OkFg`, `WarnBg/WarnFg`,
  `ErrBg/ErrFg` through the `ToneBg`/`ToneFg` converters; no new theme entries were needed.
- D7: the CSV column `Result` holds the log name of the result (`ok`, `ordered`, `timed out`, …) with ` (asked)`
  appended; the REQ number is in its own column `Request`.
- D4: the page implements `IActivatablePage` of the Connection change (#28): `MainViewModel` calls `Activate` when the
  page becomes current in the visible window and `Deactivate` when it is left or the window is hidden; the view runs
  its 1 s `DispatcherTimer` only while `IsActive`, instead of its own `IsVisibleChanged` hook.
- `snow_get_request` logs the request `sys_id` only (its argument, a REQ or RITM number, is not logged); the details
  panel shows that `sys_id` as the request with its link.
