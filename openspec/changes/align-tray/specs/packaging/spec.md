## MODIFIED Requirements

### Requirement: Per-user installer without UAC
`SnowMcp-win-Setup.exe` SHALL install for the current user only into `%LOCALAPPDATA%\SnowMcp\`, SHALL NOT
trigger a UAC prompt, SHALL create a Start-menu shortcut "Snow MCP Manager", SHALL turn on "Start with Windows" and SHALL
start the Manager after installation. Uninstall SHALL remove `%LOCALAPPDATA%\SnowMcp\`, the shortcut and the
"Start with Windows" value.

#### Scenario: Install as standard user
- **WHEN** a standard user without admin rights runs `SnowMcp-win-Setup.exe`
- **THEN** installation completes without a UAC prompt, the Start menu has "Snow MCP Manager", "Start with Windows" is on and the Manager runs in the tray
