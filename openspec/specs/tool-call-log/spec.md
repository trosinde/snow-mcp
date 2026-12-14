# tool-call-log Specification

## Purpose
The record of every tool call: one JSON line per call in the data folder, its fields and result values, privacy rules and retention.

## Requirements

### Requirement: One record per tool call
Each tool call SHALL append one JSON object on one line to `calls-yyyyMMdd.jsonl` (UTC date) in
`%LOCALAPPDATA%\SnowMcpData\logs\`, with `time` (UTC, ISO 8601), `tool`, `client` (MCP client name or `null`),
`result`, `error` (the error text or `null`), `results` (number of results) and `ms` (duration). Calls refused
before the tool runs (bad argument, unknown tool, no instance) SHALL be logged as well.

#### Scenario: Search logged
- **WHEN** Claude Code searches for `laptop` and gets 2 hits in 300 ms
- **THEN** one line is appended with `tool` `snow_search_items`, `client` `Claude Code`, `result` `ok`, `results` 2 and `ms` 300

#### Scenario: Error kept on one line
- **WHEN** a call fails with an error text that contains a line break and quotes
- **THEN** exactly one line is appended and it parses as JSON with that text in `error`

### Requirement: Optional record fields
A record SHALL carry, where the tool sets them: `sys_id` (the item or request the call was about), `rule` (the
order rule text), `asked` (`true` when Order resolved to Ask), `request` (REQ number) and `request_sys_id` of a
placed order. Fields that are not set SHALL be left out.

#### Scenario: Order placed after Ask
- **WHEN** an item with the rule `Ask, inherited from the category Software` is approved and ordered as REQ0010001
- **THEN** the record has `result` `ordered`, `asked` `true`, that `rule`, `request` `REQ0010001`, `request_sys_id` and the item `sys_id`

### Requirement: Result values
`result` SHALL be `ok`, `ordered` (order placed), `denied` (user denied or closed the approval window),
`timed out` (approval not answered in time), `blocked` (Order Blocked, or the tool's setting Blocked), `refused`
(form not valid or not orderable, or ServiceNow refused the order) or `error` (anything else, e.g. Manager not
running, session failure, outcome unknown).

#### Scenario: Tool setting blocked
- **WHEN** `snow_find_user` is called while "People lookup" is Blocked
- **THEN** the record has `result` `blocked` and `error` `snow_find_user is blocked in Snow MCP Manager.`

#### Scenario: Approval timed out
- **WHEN** nobody answers the approval window within 2 minutes
- **THEN** the record has `result` `timed out` and `asked` `true`

### Requirement: Nothing private in the log
Records SHALL never contain tool arguments other than a `sys_id`: no search terms, form values, people, approval
entries, cookies, `g_ck` or other session values. Error texts SHALL be the texts the tool returns.

#### Scenario: Form values not logged
- **WHEN** an item is ordered with the comment `Projekt Phoenix` for Max Muster
- **THEN** the log file contains `REQ0010001` but neither `Projekt Phoenix` nor `Max Muster`

### Requirement: Several writers
Server processes running at the same time SHALL each write their records completely: no line SHALL be lost,
cut or mixed with another. A log that cannot be written SHALL never fail the tool call.

#### Scenario: Parallel writes
- **WHEN** two processes write 200 records each to the same day file at the same time
- **THEN** the file has 400 lines and each parses as JSON

#### Scenario: Log folder not writable
- **WHEN** the log folder cannot be written
- **THEN** the tool call returns its normal answer

### Requirement: Retention
Files in the log folder whose name holds a date (`calls-`, `server-`, `service-` followed by `yyyyMMdd`) older
than 30 days SHALL be deleted by `snow-mcp.exe --stdio` at start and by the Manager at start and once a day while it
runs. Other files SHALL be kept; a file in use SHALL be skipped without error.

#### Scenario: Old file removed
- **WHEN** the Manager starts on 2026-12-14 and `calls-20261113.jsonl` and `calls-20261114.jsonl` exist
- **THEN** `calls-20261113.jsonl` is deleted and `calls-20261114.jsonl` is kept

#### Scenario: Unknown file kept
- **WHEN** the log folder holds `notes.txt`
- **THEN** it is not deleted
