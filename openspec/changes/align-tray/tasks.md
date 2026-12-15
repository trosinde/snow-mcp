# Tasks

## 1. Core and server

- [x] 1.1 `PauseSwitch`, pause check in `ToolExecutor`, `StdioServer` (D3). Verify: `TrayTests.Stop_and_resume_all_server_instances`
- [x] 1.2 `ApprovalClient.CountAsync` (D4). Verify: `TrayTests.Approval_count_reads_only_sys_ids_of_own_and_delegated_approvals`

## 2. Manager

- [x] 2.1 `TrayViewModel` with states, texts, ServiceNow count, balloons (D2, D4, D6). Verify: `TrayTests.*`
- [x] 2.2 `AutostartService`, `WindowsRunKey`, Velopack hooks, `--minimized` (D5). Verify: `TrayTests.Start_with_windows_writes_the_run_key`
- [x] 2.3 `Tray/TrayIcon.cs` (four states) and `Tray/TrayMenuWindow`, wiring in `App.xaml.cs` (D1). Verify: CI build (Windows)

## 3. Docs and check

- [x] 3.1 Manual chapters 01, 05, 10 and `docs/planning.md`
- [x] 3.2 `openspec validate --all --strict`
- [ ] 3.3 Owner check on the real instance (planning, "Tray"): icon states, approvals count and link `?id=approvals`, stop, autostart after restart
