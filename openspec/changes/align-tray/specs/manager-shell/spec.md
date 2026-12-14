## MODIFIED Requirements

### Requirement: Tray icon
The Manager SHALL show a tray icon (petrol square, mint snow star) in one of four states: running (no dot), attention
(yellow dot: approval window open or sign-in waits for a confirmation), error (red dot: no instance or Edge not
found), stopped (grey with pause bars). A click SHALL open the tray menu; a double click the main window.

#### Scenario: Exit with open request
- **WHEN** an approval window is open and the user chooses `Exit`
- **THEN** the server gets `Denied by the user.` and the Manager ends

#### Scenario: Sign-in waits
- **WHEN** the session service reports `SigningIn`
- **THEN** the icon shows the yellow dot and one balloon `Confirm the sign-in in Edge` appears; a click on it opens `Connection`

## ADDED Requirements

### Requirement: Tray menu
The tray menu SHALL show the header `Snow MCP Manager` with a status dot and `<sign-in state> · N clients active` (or
`Server paused`), the instance line with status dot, host and sign-in hint (a click opens `Connection`), then
`Open manager`, `Open approvals (N)`, `ServiceNow approvals (N) ↗`, `Sign in again`, `Stop all server instances` (while
stopped `Resume all server instances`), `Start with Windows` with check mark and `Exit`.

#### Scenario: Open approvals
- **WHEN** one approval window is open and the user chooses `Open approvals (1)`
- **THEN** the approval window comes to the front

#### Scenario: No instance
- **WHEN** no instance is set up
- **THEN** the instance line reads `Set up instance` with a red dot and the icon shows the red dot

### Requirement: ServiceNow approvals in the tray
`ServiceNow approvals (N) ↗` SHALL show the number of approvals waiting for the user in ServiceNow, own and delegated
(the list of `snow_list_my_approvals`), at most `99+`, or `(–)` when not read. The Manager SHALL read it once an hour
and when the menu opens and the last read is older than 5 minutes; a click SHALL open `<instance>/<portal>?id=approvals`.

#### Scenario: Count shown
- **WHEN** three approvals wait for the user
- **THEN** the menu shows `ServiceNow approvals (3) ↗`

### Requirement: Stop and resume
`Stop all server instances` SHALL create the file `paused` in the data folder; while it exists every tool call of every
server SHALL fail with `Paused by the user.` and be logged as denied. `Resume all server instances` SHALL delete it.

#### Scenario: Call while stopped
- **WHEN** the user chose `Stop all server instances` and the assistant calls a tool
- **THEN** the call fails with `Paused by the user.` and the tray icon is grey with pause bars

### Requirement: Start with Windows
`Start with Windows` SHALL add or remove the value `SnowMcpManager` (`"<Manager path>" --minimized`) under
`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`; with `--minimized` the Manager SHALL start in the tray without the
main window.

#### Scenario: Switched on
- **WHEN** the user checks `Start with Windows`
- **THEN** the Run key holds the Manager path with `--minimized` and the check mark is shown

### Requirement: Tray tooltip
The tooltip SHALL read `Snow MCP Manager – <status>`, or `Snow MCP Manager – Open approvals (N)` while approval windows
are open.

#### Scenario: Approval window open
- **WHEN** one approval window is open
- **THEN** the tooltip reads `Snow MCP Manager – Open approvals (1)`
