# Tasks

## 1. Record and writer (Core)

- [x] 1.1 `ToolCallRecord`, `ToolResult` and JSON line `FileToolLog` writing `calls-yyyyMMdd.jsonl` with snake_case fields, `null` fields left out except `client` and `error` (D1, D2) – verify: `ToolLogTests.One_json_line_per_call`, `ToolLogTests.Error_with_line_break_stays_one_line`
- [x] 1.2 Exclusive append with retry, never throws (D3) – verify: `ToolLogTests.Parallel_writers_lose_no_line` (two instances, 2 × 200 records, 400 valid lines), `ToolLogTests.Unwritable_folder_does_not_fail_the_call`
- [x] 1.3 `ToolInvocation.LogResult`/`LogAsked`/`LogRequest`/`LogRequestSysId` replace `LogDetail`; `OrderTools` and `ToolExecutor` mapping (D2) – verify: `OrderToolTests` (ordered after Ask, denied, timed out, blocked, refused, no Manager -> error), `ToolLogTests.Blocked_tool_setting_logged_as_blocked`, `ToolLogTests.Refusal_before_handler_logged`
- [x] 1.4 Move existing tests to the record: `CatalogTestSupport.ListToolLog` holds `ToolCallRecord`s; `CatalogServerTests.Search_line_has_tool_and_count_not_the_term` and `Error_line_keeps_one_line`, `OrderToolTests.Form_values_never_logged` (also no `Max Muster`), and the tests reading `ListToolLog` in `ApprovalToolTests`, `RequestToolTests`, `CatalogReadTests`, `CatalogPermissionToolTests`, `CatalogPageTests` – verify: `dotnet test --solution SnowMcp.slnx` green

## 2. Reader, export, retention (Core)

- [x] 2.1 `ToolCallLogReader` with per-file offsets, partial last line read next time, bad lines skipped, new day file picked up, 30-day window (D4) – verify: `ToolLogReaderTests.Reads_only_new_records`, `ToolLogReaderTests.Partial_line_read_later`, `ToolLogReaderTests.Damaged_line_skipped`, `ToolLogReaderTests.New_day_file`
- [x] 2.2 `ToolCallCsv.Write` (D7) – verify: `ToolCallCsvTests.Header_bom_and_semicolons`, `ToolCallCsvTests.Formula_prefixed`, `ToolCallCsvTests.Quotes_and_line_breaks`
- [x] 2.3 `ToolLogRetention.Run` (D8): `calls-`, `server-`, `service-` older than 30 days deleted, others and files in use kept – verify: `ToolLogRetentionTests.Old_file_removed` (spec dates 2026-11-13 / 2026-11-14 on 2026-12-14), `ToolLogRetentionTests.Unknown_file_kept`, `ToolLogRetentionTests.Locked_file_skipped` (Windows only)
- [x] 2.4 `StdioServer` runs the retention at start without writing to stdout – verify: `McpProcessTests` (old `calls-` file in `SNOWMCP_DATA` gone after start, stdout only MCP)

## 3. View model (Manager.Core, Linux-testable)

- [x] 3.1 `LogPageViewModel` and `LogRow`: columns, `–` for missing client/rule, newest first, result text with `(asked)` and pill level, empty text `No tool calls in the last 30 days.` – verify: `LogPageTests.Newest_first`, `LogPageTests.Result_text_and_colour` (one case per spec result), `LogPageTests.Empty_text`
- [x] 3.2 Result filter list and search placeholder exactly as in the spec, combined filtering (tool, client, REQ, `sys_id`, case-insensitive) – verify: `LogPageTests.Search_by_req_number`, `LogPageTests.Asked_filter`, `LogPageTests.Filter_and_search_together`
- [x] 3.3 Details panel: fields, item name from the cache, item/request links by tool, plain text without instance, `Select a call to see its details.` – verify: `LogPageTests.Request_link`, `LogPageTests.Item_name_from_cache`, `LogPageTests.No_instance_no_link`
- [x] 3.4 `Poll()` and `Activate()`: new rows on top, filter/search/selection kept, full reload on activate – verify: `LogPageTests.Poll_adds_new_call_and_keeps_selection`
- [x] 3.5 `IFileDialogs` (implemented as the existing `IDialogs.SaveFile`, see design "Implementation notes") and Export command: shown rows oldest first, default name `snow-mcp-log-yyyyMMdd.csv`, status `<n> entries exported.`, cancel writes nothing – verify: `LogPageTests.Filtered_export`, `LogPageTests.Export_cancelled`
- [x] 3.6 Privacy note constant with the spec text – verify: `LogPageTests.Privacy_note_text`
- [x] 3.7 `MainViewModel`: nav entry `Log` after `Catalog & permissions`, `Page` follows `Current` (D9) – verify: `SmokeTests` / `MainViewModelTests.Log_after_catalog_and_page_switches`

## 4. WPF (Manager)

- [x] 4.1 `Views/LogView.xaml` in the AzDO layout (header `Log`, search, result filter, `Export`, data grid, right card `Call details` with links and privacy note), pill colours from `Theme.xaml` – verify: build on Linux (`dotnet build SnowMcp.slnx`), manual check on Windows – done; the manual part moved to the final manual test (docs/planning.md)
- [x] 4.2 `MainWindow.xaml` data template and nav icon, `App.xaml.cs` composition (`ToolCallLogReader`, `IFileDialogs` with `SaveFileDialog`, retention at start and 24 h timer), `DispatcherTimer` 1 s only while the page is visible – verify: manual check on Windows: run `snow-mcp.exe --stdio` from a client, new call appears within 2 s; page hidden -> no file reads (Process Monitor or breakpoint) – done; the manual part moved to the final manual test (docs/planning.md)
- [x] 4.3 Manual check of the look against the AzDO Log page and of links opening in the default browser – verify: owner, final manual test – done; the manual part moved to the final manual test (docs/planning.md)

## 5. Docs, merge order and checks

- [x] 5.1 `docs/development.md`: log folder, `calls-yyyyMMdd.jsonl` fields and result values, retention; `docs/planning.md`: step 4 status and final manual test item "Log page shows the order, the denied and the timed-out call with rule; REQ link opens"; `CLAUDE.md` layout row `SnowMcp.Manager` lists the page "Log" – verify: owner reads them at the final manual test – done; the manual part moved to the final manual test (docs/planning.md)
- [x] 5.2 Merge with the parallel `Connection` and `MCP clients` changes: rebase on whichever merged first and keep the navigation order `Connection`, `Catalog & permissions`, `Log`, `MCP clients` in `MainViewModel`, `MainWindow.xaml` and the `manager-shell` delta – verify: `MainViewModelTests.Log_after_catalog_and_page_switches`, `openspec validate --all --strict`
- [x] 5.3 Full run – verify: `dotnet test --solution SnowMcp.slnx`, `openspec validate --all --strict`, `python3 build/check-licenses.py SnowMcp.slnx`, CI green on Windows and Linux, `git diff main -- Directory.Packages.props` empty

## Workflow follow-up

- Final manual test: Log page on the company laptop with real calls (no screenshots with real data in the repo).
- After merge: `openspec archive add-log-page`.
