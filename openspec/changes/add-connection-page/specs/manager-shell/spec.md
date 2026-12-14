## MODIFIED Requirements

### Requirement: Main window
The main window SHALL have the title `Snow MCP Manager` and a navigation that starts with `Connection`, then
`Catalog & permissions`. It SHALL open on `Connection` while no instance is configured and on `Catalog & permissions`
otherwise. Closing the main window SHALL hide it; the Manager keeps running in the tray.

#### Scenario: Close hides
- **WHEN** the user closes the main window
- **THEN** the tray icon stays and approval requests are still shown

#### Scenario: First start without instance
- **WHEN** `settings.json` has no valid `instanceUrl` and the main window opens
- **THEN** the page `Connection` is shown and `Connection` is the first navigation entry

#### Scenario: Start with instance
- **WHEN** an instance is configured and the main window opens
- **THEN** the page `Catalog & permissions` is shown
