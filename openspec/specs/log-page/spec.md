# log-page Specification

## Purpose
The Manager page "Log": every tool call with client, result, rule and duration, filtered, searched and exported, without arguments or personal data.

## Requirements

### Requirement: Call list
The page `Log` SHALL list the tool calls of the last 30 days, newest first, with the columns `Time` (local,
`yyyy-MM-dd HH:mm:ss`), `Client`, `Tool`, `Result`, `Rule` and `Duration` (`0.0 s`). A missing client or rule
SHALL show `–`. Without calls the list SHALL show `No tool calls in the last 30 days.` Lines that cannot be read
SHALL be skipped.

#### Scenario: Newest first
- **WHEN** `snow_get_item` was called at 08:00 and `snow_order_item` at 08:05
- **THEN** the `snow_order_item` row is the first row

#### Scenario: Damaged line
- **WHEN** a day file holds one line that is not JSON between two valid records
- **THEN** the page shows the two records and no error

### Requirement: Result column
`Result` SHALL show `OK`, `ordered <REQ number>`, `denied`, `timed out`, `blocked`, `refused` or `error`, with
`(asked)` appended when the call went through the approval window. `OK` and ordered SHALL be green; denied, timed
out, blocked and refused amber; error red.

#### Scenario: Approved order
- **WHEN** a record has `result` `ordered`, `request` `REQ0010001` and `asked` `true`
- **THEN** the row shows `ordered REQ0010001 (asked)` in green

#### Scenario: Denied
- **WHEN** a record has `result` `denied` and `asked` `true`
- **THEN** the row shows `denied (asked)` in amber

### Requirement: Filter and search
The page SHALL offer a result filter with `All results`, `OK`, `Ordered`, `Asked`, `Denied`, `Timed out`,
`Blocked`, `Refused`, `Error` (default `All results`; `Asked` = all calls with `asked`) and a search box with the
placeholder `Tool, client, REQ or sys_id` that keeps rows whose tool, client, REQ number or `sys_id` contains the
text, ignoring case. Both SHALL apply together.

#### Scenario: Search by REQ number
- **WHEN** the user types `req0010001`
- **THEN** only the order row with `REQ0010001` is shown

#### Scenario: Asked filter
- **WHEN** the filter is `Asked`
- **THEN** only calls that opened an approval window are shown, whatever their result

### Requirement: Call details
Selecting a row SHALL show in the panel `Call details`: `Time`, `Client`, `Tool`, `Result`, `Rule`, `Results`,
`Duration`, `Error` when set, `Item` (name from the local catalog cache, else the `sys_id`) and `Request` (REQ
number). Item and request SHALL be links that open them in ServiceNow (`catalog-read` link formats). Without a
selection the panel SHALL show `Select a call to see its details.`

#### Scenario: Request link
- **WHEN** the selected order row has `request_sys_id` `a` repeated 32 times on `https://snow.example.local`, portal `sp`
- **THEN** `Request` links to `https://snow.example.local/sp?id=ticket&table=sc_request&sys_id=aaaaaaaaaaaaaaaaaaaaaaaaaaaaaaaa`

#### Scenario: No instance set
- **WHEN** no instance URL is configured
- **THEN** item and request are shown as plain text without a link

### Requirement: Export
`Export` SHALL save the rows that are shown (filter and search applied), oldest first, as CSV (semicolon, UTF-8 with
BOM) with the header `Time;Client;Tool;Result;Rule;Duration (s);Item sys_id;Request` to a file the user chooses
(default name `snow-mcp-log-yyyyMMdd.csv`). Values starting with `=`, `+`, `-` or `@` SHALL be prefixed with `'`.
Afterwards the page SHALL show `<n> entries exported.`

#### Scenario: Filtered export
- **WHEN** the filter is `Denied` and 3 rows are shown and the user exports
- **THEN** the file has the header and 3 lines, and the page shows `3 entries exported.`

#### Scenario: Export cancelled
- **WHEN** the user cancels the file dialog
- **THEN** no file is written and no message is shown

### Requirement: Live update
While the page is shown, a call logged by any server process SHALL appear in the list within 2 seconds, keeping
the filter, the search and the selected row. While the page is not shown, the log SHALL not be read.

#### Scenario: New call while open
- **WHEN** the page is open and the assistant calls `snow_search_items`
- **THEN** the new row appears at the top within 2 seconds and the selected row stays selected

### Requirement: Approvals not decided on the page
The page SHALL have no Allow or Deny buttons; approvals are decided only in the approval window (`order-approval`).
A call waiting for approval SHALL appear when it ends, with its result.

#### Scenario: Pending approval
- **WHEN** an approval window is open
- **THEN** the page shows no row and no button for it until the user answers or the time runs out

### Requirement: Privacy note
The details panel SHALL show at the bottom: `Cookies, tokens, search terms, form values and people are never
logged. Retention: 30 days, local.`

#### Scenario: Note shown
- **WHEN** the page `Log` opens
- **THEN** the privacy note is shown below the details
