# Design

## D1 Reference

`trosinde/SonarQube-mcp`, `src/SonarMcp.Manager/Tray/` and AzDO MCP after `align-tray`: WinForms `NotifyIcon` with the
icon drawn in code (`TrayState`), menu as borderless WPF window `TrayMenuWindow` (36 px lines, closes on deactivation
and Esc). Snow keeps its petrol tile and mint star, as Dependency-Track keeps its violet.

## D2 States

`TrayViewModel` (Manager.Core, testable on Linux) holds the last `SessionStatus` (polled every 10 s, never starts the
service), the number of open approval windows (`ApprovalHost.Pending`), the pause flag and the ServiceNow count.
Instance level: no instance or `Unavailable` → Error; `SigningIn` → Warning; else Ok. Overall: the instance level,
raised to Warning by an open approval window or a stop. Icon: stopped wins, then Error, then Warning.

## D3 Stop and resume

The Manager does not know the servers (they connect to its pipe only for an approval), so the stop is a file:
`%LOCALAPPDATA%\SnowMcpData\paused`. `ToolExecutor` checks it right after the argument check; a paused call is logged
as `denied` with "Paused by the user.". No pipe change, works for servers started before the stop.

## D4 ServiceNow approvals

`ApprovalClient.CountAsync`: delegations, then `sysapproval_approver` with the list query and only `sys_id`, limit
100 ("99+" above). The Manager calls it through its own `SessionSnowApi` (starts the service like any call), at most
once an hour from the timer and when the menu opens and the last read is older than 5 minutes. Not while stopped,
without an instance or while Edge is missing. A `SessionException` shows "(–)". Link: `<instance>/<portal>?id=approvals`
(standard Service Portal page "My Approvals"; check on the real instance).

## D5 Start with Windows

`AutostartService` (value `SnowMcpManager`, command `"<exe>" --minimized`) like AzDO MCP. Velopack hooks
`OnAfterInstallFastCallback` / `OnBeforeUninstallFastCallback` turn it on and off. `--minimized` starts without the
main window.

## D6 Balloons

Raised by `TrayViewModel.Apply` when the sign-in state changes to `SigningIn` or `Unavailable`; not repeated while the
state stays.
