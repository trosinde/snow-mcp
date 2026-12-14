## MODIFIED Requirements

### Requirement: Main window
The main window SHALL have the title `Snow MCP Manager` and a navigation whose entries keep the design order
`Connection`, `Catalog & permissions`, `Log`, `MCP clients`; an entry appears once its page exists (this change adds
`MCP clients`). It SHALL open on `Catalog & permissions`. Closing the main window SHALL hide it; the Manager keeps
running in the tray.

#### Scenario: Close hides
- **WHEN** the user closes the main window
- **THEN** the tray icon stays and approval requests are still shown

#### Scenario: MCP clients entry last
- **WHEN** the main window opens
- **THEN** `MCP clients` is the last navigation entry and selecting it shows the page "Connect MCP clients"
