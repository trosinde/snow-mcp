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
The main window SHALL have the title `Snow MCP Manager`, a navigation in the order `Connection`,
`Catalog & permissions`, `Log`, `MCP clients`. It SHALL open on `Connection` while no instance is configured and on
`Catalog & permissions` otherwise. A page whose change is not applied yet SHALL be left out; the order of the others
stays. Closing the main window SHALL hide it; the Manager
keeps running in the tray.

#### Scenario: Close hides
- **WHEN** the user closes the main window
- **THEN** the tray icon stays and approval requests are still shown

#### Scenario: Log in the navigation
- **WHEN** the main window opens with the pages `Catalog & permissions` and `Log`
- **THEN** the navigation shows `Catalog & permissions` and then `Log`, and `Log` opens the page "Log"

#### Scenario: First start without instance
- **WHEN** `settings.json` has no valid `instanceUrl` and the main window opens
- **THEN** the page `Connection` is shown and `Connection` is the first navigation entry

#### Scenario: Start with instance
- **WHEN** an instance is configured and the main window opens
- **THEN** the page `Catalog & permissions` is shown

#### Scenario: MCP clients entry last
- **WHEN** the main window opens with all four pages
- **THEN** `MCP clients` is the last navigation entry and selecting it shows the page "Connect MCP clients"
