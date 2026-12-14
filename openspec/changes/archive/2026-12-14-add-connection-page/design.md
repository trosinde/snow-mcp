## Context

The Manager has one page (`Catalog & permissions`); `MainViewModel.Page` always returns it and the main window has no
page switch yet. The instance is read from `%APPDATA%\SnowMcp\settings.json` by `SnowSettings.Load` on every call
(`instanceUrl`, `portalPath`, `testing`); nothing writes the file. The session service (`snow-mcp.exe service`, pipe
`SnowMcp.Session.<SID>`) answers `ping`, `status` (`State`, `Clients`, `Host`), `stopEdge` and `call`; its Edge keeps
cookies in its own profile folder `AppPaths.EdgeProfileDirectory` (`%LOCALAPPDATA%\SnowMcpData\EdgeProfile`), which
persists between Edge starts. The Manager talks to the service through `SessionSnowApi`, which starts the service
when needed and keeps one connection for the life of the Manager. `snow-mcp.exe check` reads
`/api/now/ui/user/current_user` and on purpose prints no user data. The catalog cache (`catalog-cache.json`) is not
keyed by instance. The owner's canvas artboard "Connection" predates the pipe decision (spike 2).

## Goals / Non-Goals

**Goals:** set the instance without editing JSON; see at a glance whether the service's Edge is signed in; test,
restart and forget the Edge session; see the cache figures. All page logic in `SnowMcp.Manager.Core`, tested on Linux.

**Non-Goals:** several instances or Edge profiles; using the user's normal Edge profile; a ServiceNow logout call
(the service only sends `/api/` requests, see "Only ServiceNow API calls on the configured instance"); signing out of
the Windows or company account; the pages Overview and Settings of the canvas; Log and MCP clients (other changes).

## Decisions

### D1 Page and view model
`SnowMcp.Manager.Core/ViewModels/ConnectionPageViewModel.cs` with constructor dependencies
`Func<SnowSettings>`, `SettingsWriter`, `ISnowApi`, `ISessionControl`, `CatalogPageViewModel`, `CatalogCache`,
`TimeProvider`, `IUiDispatcher` and an `IConfirm` callback (`Func<string, bool>`) for the sign-out question, so tests
answer it. Commands: `ConnectCommand`, `TestCommand`, `SignInAgainCommand`, `SignOutCommand`, `RefreshCommand`
(`AsyncCommand`). One busy flag disables all four session buttons while one runs. UI strings are `public const` on
the view model (as in `CatalogPageViewModel`) so tests compare them with the spec. View:
`SnowMcp.Manager/Views/ConnectionView.xaml`, cards in the style of `CatalogPermissionsView` and the canvas.

### D2 Validation and normalisation of the input
`SnowSettings.ParseInstance` and `IsPortalPath` become `public` (no behaviour change), and `SnowSettings` gets
`AllowLoopbackHttp` (init property, filled by `Parse`) so the page validates exactly like the service, including the
test-only loopback `http`. The URL is stored as `uri.GetLeftPart(UriPartial.Authority)` (no trailing slash), the
portal path as typed after `Trim()`. Alternative: own regex in the Manager. Rejected: two rules would drift.

### D3 Writing `settings.json` with comments kept
`SnowMcp.Manager.Core/Settings/SettingsWriter.cs` reads the file text, calls `JsoncEditor.SetProperty` for
`instanceUrl` and `portalPath`, writes to `settings.json.tmp` in the same folder and moves it over the file
(`File.Move(overwrite: true)`). It creates the folder (`Directory.CreateDirectory`) and, for a missing file, starts
from `{}`. A `ClientConfigException` from the editor becomes `Settings not saved: <message>`; IO errors the same.
Path: `AppPaths.SettingsFile`, so `SNOWMCP_SETTINGS` redirects it in tests.
`JsoncEditor` is the comment-preserving editor of AzDO-mcp (`AzdoMcp.Manager.Core/Clients/JsoncEditor.cs`) that the
MCP clients page change also copies 1:1. Whichever change is applied first copies it to
`src/SnowMcp.Manager.Core/Clients/JsoncEditor.cs` (namespace `SnowMcp.Manager.Core.Clients`, with
`ClientConfigException` and its AzDO tests renamed); the other one reuses it. Alternative: rewrite the file with
`JsonNode`. Rejected: loses comments, which the owner asked to keep. No new package.

### D4 Session control interface
`SnowMcp.Core/Session/ISessionControl.cs`:
`Task<SessionStatus?> StatusAsync(CancellationToken)`, `Task StopEdgeAsync(CancellationToken)`,
`Task ForgetSessionAsync(CancellationToken)`; `SessionStatus(string State, int Clients, string? Host)`.
`SessionSnowApi` implements it on its existing connection. `StatusAsync` never starts the service: without an open
connection it tries `IPipeConnector.TryConnectAsync` for 1 s and returns null when nothing listens (keeps the
connection when one opens). `StopEdgeAsync` and `ForgetSessionAsync` connect like a call (start the service if
needed) and throw `SessionException` with the service's error text. Alternative: a second `SessionClient` per poll.
Rejected: every poll would be a client connect/disconnect and restart the service's 30 s last-client timer.

### D5 Forget request in the service
New op `SessionOps.ForgetSession = "forgetSession"`; `IEdgeHost.ForgetAsync()`. `EdgeHost.ForgetAsync` takes the same
`_gate` as `EnsureStartedAsync`, so calls wait (spec scenario "Call during forget"): `StopCoreAsync()`, then
`OrphanCleaner.KillEdgeUsing(profileDirectory)`, then delete the folder with up to 5 tries 200 ms apart (Edge child
processes release files late). Guards: the folder must be `AppPaths.EdgeProfileDirectory` (last segment
`EdgeProfile`, parent = data folder); a reparse point is removed as a link only, never followed. Failure:
`SessionErrors.ForgetFailed(cause)` = `Edge session could not be removed: <cause>`; the state is `Idle` (or stays
`Unavailable`). `SessionHandler` calls `timers.EdgeStopped()` and logs `forgetSession` (operation name only).
`FakeEdgeHost` records the call for handler tests. Alternative: the Manager deletes the folder itself when the
service does not run. Rejected: an MCP server could start the service and Edge in the same moment; only the service
can order delete and start. The forget op therefore always runs in the service, started if needed.

### D6 Sign in again
`stopEdge`, then the connection test. With the persisted profile the restart reuses the stored cookies; if the
ServiceNow session expired, the company sign-in runs and shows the window only for a confirmation (existing
"Sign-in without user input"). No protocol change. For a sign-in from scratch the user uses
`Sign out & forget session`.

### D7 Test and the user's name
The test sends `GET /api/now/ui/user/current_user` through `ISnowApi` (same path as `CheckCommand.CurrentUserPath`;
the constant moves to `SnowMcp.Core.Session.SessionPaths.CurrentUser` and both use it). Texts as in `check`
(`SessionErrors.Connected`, `ServiceNow answered <status> for the current user.`). Name: `result.user_display_name`
of the answer, else `Name not readable`. Decision: show it. The `check` command prints no user data because its
output lands in terminals, CI logs and support tickets; the Manager page is only on the user's own screen, the canvas
shows it, and it is the one way to notice that the Edge profile signed in as a different account. The name stays in
the view model (not in a log, file, tooltip or the service log, which records paths without bodies already).
Assumption: field `user_display_name` exists in `current_user`; checked at the final manual test (fixture in tests
uses `Max Muster`).

### D8 Status polling
`Activate()`/`Deactivate()` are called by `MainViewModel` when the page becomes current or is left (and when the
window hides). While active an `ITimer` of the `TimeProvider` asks `StatusAsync` every 5 s; results go through
`IUiDispatcher`. Polls do not overlap (skip when one runs). Pill and rows are computed by a pure function
`SignInView.From(SessionStatus?, bool hasInstance)` so the mapping table is tested directly.

### D9 Catalog cache and the instance change
`CatalogCache.Clear()` writes an empty cache under the existing mutex. `ConnectionPageViewModel` compares
`Host`+`Port` of the instance before and after saving and clears the cache when they differ, then
`CatalogPageViewModel.LoadAsync()`. Permission rules are kept: `sys_id`s do not collide across instances and the
user may switch back. `CatalogPageViewModel` gets `CatalogCount`, `CategoryCount`, `ItemCount`, `LastRefresh`
(`hh:mm` or `–`) and a public `ReloadFigures()` called by the Connection page on `Activate()` (MCP servers and
search add items in the meantime). `Refresh` on the Connection page executes `CatalogPageViewModel.RefreshCommand`.

### D10 Navigation and unsaved rules
`MainViewModel` takes both pages: `NavItems` = `Connection` (key `connection`), `Catalog & permissions`; `Page`
follows `Current`; start page by `SnowSettings.Instance` (spec manager-shell). Leaving `Catalog & permissions` with
unsaved rules asks the existing question (catalog-permissions-page "Save and unsaved changes"): `MainViewModel` gets
a `Func<bool> canLeaveCatalog` set by the window to `UnsavedPrompt.Resolve`; on `false` the selection stays. This is
the first page switch, so it is built here; the Log and MCP clients changes only add entries.

### Deviations from the canvas
| Canvas | Here | Reason |
|---|---|---|
| `Edge profile` select (`Work (default)`) | removed | the service owns exactly one Edge with its own profile folder (planning "Architecture", session-service); several profiles are a non-goal |
| `Session stored`: `Windows Credential Manager · shared by all clients` | `In the Edge profile of Snow MCP · cookies never leave Edge` | spike 2: session is bound to the browser; variant A (Credential Manager) dropped |
| `Mode`: `Direct (stdio) · fallback: through Edge` | row `Service`: `Running for <host> · <n> connections` / `Not running · starts with the first call` | only the pipe variant exists |
| `Last renewed`: `Today 09:12 · renews itself when it expires` | row `Last result` (time and outcome of the last test / action) | the service does not report renewals; adding it would need a protocol field without a user need |
| — | row `Edge` (state text) | planning asks for a clear Edge status in the Manager |
| `User`: `[Your name] · from the Edge session` | same, but only after a test (`Not tested yet` before) | the name comes from a `current_user` call, which starts Edge; the page does not start Edge on its own |
| pill always `Signed in` | six pill states (spec "Sign-in status pill") | the status answer has four Edge states plus no service / no instance |
| nav `Overview`, `Settings` | not added | not in scope; no spec for them |
| URL hint `https://[your-instance].service-now.com` | `https://<instance>.service-now.com` | placeholder style of the repo |

## Risks / Trade-offs

- [Polling keeps the service alive while the Manager runs] → it already does today (`SessionSnowApi` keeps its
  connection); Edge still closes after 10 min idle, which is what the "no Edge left running" rule is about.
- [Forget while an MCP call runs] → the running call fails (same as `stopEdge` today); the confirmation says so.
- [Forget only removes local cookies; the ServiceNow server session lives until it expires] → stated in Non-Goals and
  in `docs/development.md`; there is no `/api/` logout.
- [Company sign-in after forget may need MFA] → the existing confirmation window handles it; the note on the page says so.
- [`user_display_name` missing on the instance] → `Name not readable`; final manual test.
- [Merge order with the Log and MCP clients changes] → all three touch `MainViewModel`, `MainWindow.xaml`,
  `App.xaml.cs`, the manager-shell "Main window" requirement and the docs; the change merged later rebases and keeps
  the order `Connection`, `Catalog & permissions`, `Log`, `MCP clients`. `JsoncEditor`: see D3.

## Migration Plan

No data migration. Existing hand-written `settings.json` files keep working and keep their comments; the first save
only replaces `instanceUrl` and `portalPath`. Rollback: revert the PR; the forget op is unused by older clients.
