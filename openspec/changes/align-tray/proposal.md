# Proposal

## Why

All MCP servers of the family (AzDO, SonarQube, Dependency-Track, Polarion, ServiceNow, Outlook, Intranet) shall have
the same tray icon and tray menu; SonarQube MCP sets the form, AzDO MCP (pull request 8) and Polarion MCP (pull request
33) follow. Snow MCP Manager has only a WinForms context menu with "Open" and "Exit" and one icon without state. The
tray shows neither the sign-in nor open approvals, and there is no "Start with Windows": after every Windows restart
the Manager is missing, and every order set to "Ask" fails with "Snow MCP Manager is not running – approval not
possible." until the user starts it by hand.

## What changes

- **Icon** (petrol square with snow star, kept) in four states: running, attention (yellow dot: approval window open or
  sign-in waits for a confirmation), error (red dot: no instance or Edge not found), stopped (grey with pause bars).
- **Clicks**: click opens the menu, double-click the main window.
- **Menu window** like the family: header with status dot and "<sign-in state> · N clients active", the instance line
  with its sign-in state (opens "Connection"), "Open manager", "Open approvals (N)", "ServiceNow approvals (N) ↗",
  "Sign in again", "Stop all server instances" / "Resume all server instances", "Start with Windows", "Exit".
- **ServiceNow approvals**: the number of approvals waiting for the user in ServiceNow, own and delegated (the query of
  `snow_list_my_approvals`, only `sys_id`, at most 100), read once an hour and when the menu opens; a click opens the
  portal page `?id=approvals`.
- **Stop and resume** (new for Snow): a marker file `paused` in the data folder; every server checks it at each tool call
  and answers "Paused by the user.".
- **Start with Windows**: HKCU Run value `SnowMcpManager` with `--minimized`; the setup turns it on, uninstall removes it.
- **Balloons**: once per new state when the sign-in waits for a confirmation or Edge is missing; a click opens
  "Connection".

## Impact

- `SnowMcp.Core`: `PauseSwitch`, `ToolExecutor` (pause check), `ApprovalClient.CountAsync`.
- `SnowMcp.Server`: `StdioServer` passes the pause check.
- `SnowMcp.Manager.Core`: `TrayViewModel`, `AutostartService`, `TrayText`, `MainViewModel.Navigate`.
- `SnowMcp.Manager`: `Tray/`, `App.xaml.cs`, `Program.cs` (Velopack hooks), `Platform/WindowsRunKey.cs`.
- Specs `manager-shell`, `packaging`; manual chapters 01, 05, 10; `docs/planning.md`.
