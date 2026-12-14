# manager-shell Specification

## Purpose
The Snow MCP Manager process: one per user, a tray icon and a main window with navigation that hosts the pages and
the approval pipe.

## Requirements

### Requirement: Single instance
`SnowMcp.Manager.exe` SHALL run at most once per Windows user. A second start SHALL bring the running Manager's main
window to the front and exit.

#### Scenario: Second start
- **WHEN** the Manager runs and the user starts it again
- **THEN** the main window of the running Manager is shown and the second process exits

### Requirement: Tray icon
The Manager SHALL show a tray icon (petrol rounded square with a snowflake and a mint dot) with the tooltip
`Snow MCP Manager <version>` and the menu `Open` and `Exit`. A double click SHALL open the main window. `Exit` SHALL
deny all open approval requests and end the Manager.

#### Scenario: Exit with open request
- **WHEN** an approval window is open and the user chooses `Exit`
- **THEN** the server gets `Denied by the user.` and the Manager ends

### Requirement: Main window
The main window SHALL have the title `Snow MCP Manager`, a navigation with `Catalog & permissions` (the only page in
this change) and open on that page. Closing the main window SHALL hide it; the Manager keeps running in the tray.

#### Scenario: Close hides
- **WHEN** the user closes the main window
- **THEN** the tray icon stays and approval requests are still shown
