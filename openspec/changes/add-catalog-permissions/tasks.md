# Tasks

## 1. Session client to Core

- [ ] 1.1 Move `IPipeConnector`, `IServiceStarter`, `SessionClient`, `SessionSnowApi`, `NamedPipeConnector`, `ServiceStarter` (exe path parameter) and the pipe names (`UserPipes`) to `SnowMcp.Core/Session`; Server uses them – verify: `SessionClientTests`, `SessionSnowApiTests` unchanged and green; Windows `ServiceProcessTests`, `McpProcessTests` green

## 2. Rules

- [ ] 2.1 Core `Permissions/`: `PermissionValue`, `PermissionSettings`, `PermissionStore` (D2, temp-file write, damaged detection) – verify: `PermissionStoreTests` (missing file defaults, unknown value dropped, category Order Allowed read as Ask, broken JSON reported, round trip)
- [ ] 2.2 `CatalogTree` from cache plus call results (D4) and `PermissionResolver` (D3) with reasons – verify: `PermissionResolverTests` (one test per spec scenario: inherit, subcategory, item override, strictest path, Read blocks Order, reason texts, cycle = unknown)

## 3. Enforcement in the tools

- [ ] 3.1 Handlers return typed results; `ToolExecutor` applies Read (D5), the unknown-place rule with one category load, and the damaged-file error – verify: `CatalogPermissionToolTests` (blocked item not in search, blocked category hides subtree in browse, blocked item gets not-found text, paging unchanged, unplaced hit hidden only when a category Read rule exists, damaged file makes no call)
- [ ] 3.2 Tool settings `peopleLookup` and `approvals` resolved and the listing filter in place – verify: `PermissionStoreTests.ToolSettings`, `McpSetupTests` (three tools still listed)
- [ ] 3.3 Server passes the MCP client name to the executor (D12) – verify: `McpSetupTests.ClientNameReachesExecutor`

## 4. Approval path

- [ ] 4.1 Core `Approval/`: `ApprovalRequest`, protocol messages, outcome texts (spec), `ApprovalGate` (D7, lazy connect, register, timeout with cancel, broken pipe) – verify: `ApprovalGateTests` with an in-memory Manager (approved, denied, timeout sends cancel, no Manager, pipe break)
- [ ] 4.2 Manager.Core `ApprovalHost` (D8) with transport abstraction – verify: `ApprovalHostTests` (two servers, answer routed to the right one, cancel raises Closed, lost connection closes its requests, `show` raises ShowRequested)
- [ ] 4.3 Server `approval-demo` (placeholder data, exit 0/1) and `testing.approvalSeconds` – verify: `ProgramTests.ApprovalDemoWithoutManager` (prints `Snow MCP Manager is not running – approval not possible.`, exit 1)

## 5. Manager shell

- [ ] 5.1 Theme, Mvvm base, `MainWindow` with navigation, `TrayIcon` (Open, Exit, double click), hide on close (D10) – verify: Windows build of `SnowMcp.Manager`; `MainViewModelTests` (navigation item, title)
- [ ] 5.2 Single instance with `show` over the Manager pipe (D9), Manager hosts `ApprovalHost` on start, `Exit` denies open requests – verify: Windows `ManagerProcessTests.SecondStartExits` and `ManagerProcessTests.ApprovalDemoTimesOut` (Manager running, `approvalSeconds` 3, demo exits 1 with the timeout text)
- [ ] 5.3 `ApprovalWindow` as in the canvas without "Always allow" (header, countdown, badge, title with link, rows, form values, "What happens", `Deny`, `Order`, Esc and close = Deny, stacking) – verify: `ApprovalViewModelTests` (title text, rule row, countdown text `Denied in 1:42`, close = deny); look checked in the final manual test

## 6. Catalog & permissions page

- [ ] 6.1 `CatalogPageViewModel` and rows (D11): load catalogs and top categories, open category with 50 items, `Load 50 more · <n> not loaded`, counts, choices per level with `Inherit`, faded inherited values, `override`, effective texts – verify: `CatalogPageViewModelTests` with `FakeSnowApi` and the fixtures
- [ ] 6.2 Search, `Show` filter, `Refresh`, cache figures, no-instance text, session error line – verify: `CatalogPageViewModelTests` (search hits with rules, each filter, figures text)
- [ ] 6.3 `Save` through `PermissionStore`, `HasChanges`, leave prompt `Save changes to the permissions?`, tool settings `People lookup` and `Approvals` – verify: `CatalogPageViewModelTests` (save writes file, rule used by `ToolExecutor` afterwards, prompt only with changes)
- [ ] 6.4 WPF view `CatalogPermissionsView` bound to the view model, legend, links open the browser – verify: Windows build; look checked in the final manual test

## 7. Docs and checks

- [ ] 7.1 `docs/development.md` (rules file, resolution, approval pipe, `approval-demo`, Manager start), `CLAUDE.md` layout – verify: owner reads it at the final manual test
- [ ] 7.2 Full run – verify: `dotnet test --solution SnowMcp.slnx`, `openspec validate --all --strict`, CI green on Windows and Linux, no new package (`git diff main -- Directory.Packages.props` empty)

## Workflow follow-up

- Final manual test (docs/planning.md): set rules on the real catalog, check search hides blocked items, `approval-demo` with `Order` and `Deny`, window look, single instance.
- After merge: `openspec archive add-catalog-permissions`.
