# Tasks

## 1. Session service: forget request

- [x] 1.1 `SessionOps.ForgetSession`, `SessionErrors.ForgetFailed`, `IEdgeHost.ForgetAsync`, `SessionHandler` case with `timers.EdgeStopped()` and log line `forgetSession` (D5); `FakeEdgeHost` records it – verify: `ProtocolTests.Forget_request_is_answered`, `ProtocolTests.Forget_failure_names_the_cause` (fake throws `IOException`; answer starts with `Edge session could not be removed: `)
- [x] 1.2 `EdgeHost.ForgetAsync` under `_gate`: stop, orphan cleanup, delete with 5 tries, path guard, reparse point removed as link only (D5) – verify: Windows tests `ServiceProcessTests.Forget_removes_profile_and_leaves_no_Edge` (no `msedge.exe` with the folder, folder gone, status `Idle`, next call creates the folder again) and `ServiceProcessTests.Call_during_forget_waits`; Linux test `EdgeProfileGuardTests.Refuses_other_folders`
- [x] 1.3 `SessionPaths.CurrentUser` shared by `CheckCommand` and the Manager (D7) – verify: `ServiceProcessTests.Check_starts_the_service_and_reports_the_connection` still green

## 2. Core helpers

- [x] 2.1 `SnowSettings.ParseInstance`/`IsPortalPath` public, `AllowLoopbackHttp` property (D2) – verify: `SettingsTests` (existing) plus `SettingsTests.Loopback_flag_is_exposed`
- [x] 2.2 `ISessionControl` and `SessionStatus`; `SessionSnowApi` implements it; `StatusAsync` never calls the starter (D4) – verify: `SessionClientTests.Status_without_service_returns_null_and_starts_nothing`, `SessionClientTests.Forget_and_stop_start_the_service`
- [x] 2.3 `CatalogCache.Clear()` under the cache mutex (D9) – verify: `CatalogReadTests.Cache_clear_empties_all_sections` (done as `CatalogCacheTests.Cache_clear_empties_all_sections`, next to the other cache tests)

## 3. Manager.Core

- [x] 3.1 `JsoncEditor` (+ `ClientConfigException`, tests) in `SnowMcp.Manager.Core/Clients` – copied 1:1 from AzDO-mcp unless the MCP clients change already brought it (D3; brought by the Manager groundwork PR #25, its tests are `ManagerGroundworkTests.Jsonc_*`) – verify: `JsoncEditorTests` green; only one copy in the solution (`git grep -l "class JsoncEditor"` shows one file)
- [x] 3.2 `SettingsWriter` (D3): set two keys, keep comments, order and `testing`, create folder and file, temp file plus move, broken file untouched – verify: `SettingsWriterTests` (one test per scenario of "Settings are written in place")
- [x] 3.3 `CatalogPageViewModel`: `CatalogCount`, `CategoryCount`, `ItemCount`, `LastRefresh`, `ReloadFigures()` (D9) – verify: `CatalogPageTests.Figures_follow_the_cache`; existing `CatalogPageTests` green
- [x] 3.4 `SignInView.From` mapping of status to pill, `Edge` and `Service` texts (D8) – verify: `ConnectionPageTests.Pill_and_rows_per_state` (theory over `Idle`, `Running`, `SigningIn`, `Unavailable`, no service, no instance)
- [x] 3.5 `ConnectionPageViewModel` (D1, D2, D6, D7, D9): fields from settings, validation texts, connect (save, cache clear on host change, test, catalog load only on success), test, sign in again (`stopEdge` then test), sign out with confirmation, figures, refresh, busy flag – verify: `ConnectionPageTests`, one test per scenario of `specs/connection-page/spec.md`, with fake `ISnowApi`/`ISessionControl`, temp `SNOWMCP_SETTINGS`, `ManualTimeProvider`
- [x] 3.6 Status polling every 5 s while active, no overlap, stops on `Deactivate()` (D8) – verify: `ConnectionPageTests.Status_is_polled_only_while_active` (advance `ManualTimeProvider`)
- [x] 3.7 Name stays in memory: no file under the temp data and settings folders contains `Max Muster` after test, sign-out and connect – verify: `ConnectionPageTests.Name_never_written`
- [x] 3.8 `MainViewModel`: nav `Connection`, `Catalog & permissions`; `Page` follows `Current`; start page by instance; `canLeaveCatalog` guard; `Activate`/`Deactivate` of the Connection page (D10) – verify: `ManagerShellTests.Connection_first_and_start_page`, `ManagerShellTests.Unsaved_rules_keep_the_catalog_page`

## 4. WPF

- [x] 4.1 `Views/ConnectionView.xaml` (three cards, pill, rows, buttons, note, figures, URL hint) and the sign-out dialog (`Sign out` / `Cancel`) – verify: `dotnet build SnowMcp.slnx` on Linux and Windows; manual check on Windows against the canvas and the deviation table – done; the manual part moved to the final manual test (docs/planning.md)
- [x] 4.2 `MainWindow.xaml` data template and nav icon; `MainWindow.xaml.cs` sets `canLeaveCatalog` to `UnsavedPrompt.Resolve`; `App.xaml.cs` builds `SettingsWriter`, `ConnectionPageViewModel` with `SessionSnowApi` as `ISessionControl`, hides call `Deactivate()` – verify: `ManagerProcessTests` green; manual check: second Manager start still only shows the window – done; the manual part moved to the final manual test (docs/planning.md)

## 5. Docs and checks

- [x] 5.1 `docs/development.md` (Manager section: Connection page, forget request, what "Sign out & forget session" removes and what not), `docs/planning.md` (status of this change, final manual test: connect from the page, `Sign in again`, `Sign out & forget session` with MFA note, name shown, comments in `settings.json` kept), `CLAUDE.md` layout line of `SnowMcp.Manager` – verify: owner reads them at the final manual test – done; the manual part moved to the final manual test (docs/planning.md)
- [x] 5.2 Full run – verify: `dotnet test --solution SnowMcp.slnx`, `openspec validate --all --strict`, CI green on Windows and Linux, `git diff main -- Directory.Packages.props` empty

## Workflow follow-up

- Final manual test on the company laptop: connect from the page, test, sign in again, sign out and forget, MFA window behaviour, `user_display_name` present.
- After merge: `openspec archive add-connection-page`; the later of this change and the Log / MCP clients changes keeps the nav order `Connection`, `Catalog & permissions`, `Log`, `MCP clients` in manager-shell "Main window".
