# Tasks

## 1. Session client to Core

- [x] 1.1 Move `IPipeConnector`, `IServiceStarter`, `SessionClient`, `SessionSnowApi`, `NamedPipeConnector`, `ServiceStarter` (exe path parameter) and the pipe names (`UserPipes`) to `SnowMcp.Core/Session`; Server uses them – verify: `SessionClientTests`, `SessionSnowApiTests` unchanged and green; Windows `ServiceProcessTests`, `McpProcessTests` green

## 2. Rules

- [x] 2.1 Core `Permissions/`: `PermissionValue`, `PermissionSettings`, `PermissionStore` (D2, temp-file write, damaged detection) – verify: `PermissionStoreTests` (missing file defaults, unknown value dropped, category Order Allowed read as Ask, broken JSON reported, round trip)
- [x] 2.2 `CatalogTree` from cache plus call results (D4) and `PermissionResolver` (D3) with reasons – verify: `PermissionResolverTests` (one test per spec scenario: inherit, subcategory, item override, strictest path, Read blocks Order, reason texts, cycle = unknown)

## 3. Enforcement in the tools

- [x] 3.1 Handlers return typed results; `ToolExecutor` applies Read (D5), the unknown-place rule with one category load, and the damaged-file error – verify: `CatalogPermissionToolTests` (blocked item not in search, blocked category hides subtree in browse, blocked item gets not-found text, paging unchanged, unplaced hit hidden only when a category Read rule exists, damaged file makes no call)
- [x] 3.2 Tool settings `peopleLookup` and `approvals` resolved and the listing filter in place – verify: `PermissionStoreTests.ToolSettings`, `McpSetupTests` (three tools still listed)
- [x] 3.3 Server passes the MCP client name to the executor (D12) – verify: `McpSetupTests.Client_name_reaches_the_log`

## 4. Approval path

- [x] 4.1 Core `Approval/`: `ApprovalRequest`, protocol messages, outcome texts (spec), `ApprovalGate` (D7, lazy connect, register, timeout with cancel, broken pipe) – verify: `ApprovalPathTests` with an in-memory pipe (approved, denied, timeout sends cancel, no Manager, Manager gone), `ApprovalTextTests`
- [x] 4.2 Manager.Core `ApprovalHost` (D8) with transport abstraction – verify: `ApprovalPathTests` (two servers, answer routed to the right one, cancel raises Closed, ended server closes its windows, `show` reaches the Manager, Exit denies all)
- [x] 4.3 Server `approval-demo` (placeholder data, exit 0/1) and `testing.approvalSeconds` – verify: `ApprovalPathTests.Demo_prints_the_outcome`, Windows `ManagerProcessTests.Approval_demo_without_Manager_is_refused` (prints `Snow MCP Manager is not running – approval not possible.`, exit 1), `ProgramTests.Approval_demo_needs_Windows`

## 5. Manager shell

- [x] 5.1 Theme, Mvvm base, `MainWindow` with navigation, `TrayIcon` (Open, Exit, double click), hide on close (D10) – verify: Windows build of `SnowMcp.Manager`; `SmokeTests.Main_window_title_navigation_and_tray_menu`
- [x] 5.2 Single instance with `show` over the Manager pipe (D9), Manager hosts `ApprovalHost` on start, `Exit` denies open requests – verify: Windows `ManagerProcessTests.Second_start_exits` and `ManagerProcessTests.Approval_demo_times_out_in_the_Manager` (Manager running, `approvalSeconds` 3, demo exits 1 with the timeout text)
- [x] 5.3 `ApprovalWindow` as in the canvas without "Always allow" (header, countdown, badge, title with link, rows, form values, "What happens", `Deny`, `Order`, Esc and close = Deny, stacking) – verify: `ApprovalTextTests.Window_texts` (title text, rule row, countdown text `Denied in 1:42`); close = deny and look checked in the final manual test

## 6. Catalog & permissions page

- [x] 6.1 `CatalogPageViewModel` and rows (D11): load catalogs and top categories, open category with 50 items, `Load 50 more · <n> not loaded`, counts, choices per level with `Inherit`, faded inherited values, `override`, effective texts – verify: `CatalogPageTests` with `FakeSnowApi` and the fixtures
- [x] 6.2 Search, `Show` filter, `Refresh`, cache figures, no-instance text, session error line – verify: `CatalogPageTests` (search hits with rules, each filter, figures text)
- [x] 6.3 `Save` through `PermissionStore`, `HasChanges`, leave prompt `Save changes to the permissions?`, tool settings `People lookup` and `Approvals` – verify: `CatalogPageTests` (save writes file, rule used by `ToolExecutor` afterwards, prompt only with changes)
- [x] 6.4 WPF view `CatalogPermissionsView` bound to the view model, legend, links open the browser – verify: Windows build; look checked in the final manual test

## 7. Docs and checks

- [x] 7.1 `docs/development.md` (rules file, resolution, approval pipe, `approval-demo`, Manager start), `CLAUDE.md` layout – verify: owner reads it at the final manual test
- [x] 7.2 Full run – verify: `dotnet test --solution SnowMcp.slnx`, `openspec validate --all --strict`, CI green on Windows and Linux, no new package (`git diff main -- Directory.Packages.props` empty)

## Workflow follow-up

- Final manual test (docs/planning.md): set rules on the real catalog, check search hides blocked items, `approval-demo` with `Order` and `Deny`, window look, single instance.
- After merge: `openspec archive add-catalog-permissions`.
