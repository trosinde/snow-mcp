## MODIFIED Requirements

### Requirement: Main window
The main window SHALL have the title `Snow MCP Manager`, a navigation in the order `Connection`,
`Catalog & permissions`, `Log`, `MCP clients` and open on `Catalog & permissions`. A page whose change is not
applied yet SHALL be left out; the order of the others stays. Closing the main window SHALL hide it; the Manager
keeps running in the tray.

#### Scenario: Close hides
- **WHEN** the user closes the main window
- **THEN** the tray icon stays and approval requests are still shown

#### Scenario: Log in the navigation
- **WHEN** the main window opens with the pages `Catalog & permissions` and `Log`
- **THEN** the navigation shows `Catalog & permissions` and then `Log`, and `Log` opens the page "Log"
