## MODIFIED Requirements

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
