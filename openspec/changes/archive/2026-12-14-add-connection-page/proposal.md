## Why

Today the instance URL and portal path can only be set by editing `%APPDATA%\SnowMcp\settings.json` by hand, and the
user cannot see whether the session service is signed in, test it, or remove a stuck Edge session. docs/planning.md
already names "the Connection page" (portal path setting) and asks for a clear status and "Stop Edge" in the
Manager; the owner's UI canvas has an artboard "Connection" that this change implements, adapted to the pipe
session service.

## What Changes

- New Manager page `Connection` with three cards:
  - `Instance`: `ServiceNow URL` and `Portal path` (default `sp`), button `Connect & load catalog`. Writes
    `instanceUrl` and `portalPath` into `settings.json`, keeps every other key and comment, validates like the
    session service, tests the sign-in and loads catalogs and top-level categories.
  - `Sign-in`: status pill and rows from the session service's `status` answer (Edge state, connections, host) and
    from the last test (user's display name, time, result); buttons `Test connection`, `Sign in again`,
    `Sign out & forget session`; the MFA note from the canvas.
  - `Catalog cache`: figures `catalogs`, `categories`, `items loaded`, `last refresh`, button `Refresh` and the
    note on lazy item loading.
- Session service: new pipe request `forgetSession` that closes Edge and deletes the service's own Edge profile
  folder before any further call starts Edge. `Sign in again` uses the existing `stopEdge` plus a test call.
- Changing the instance host empties the catalog cache (it is not keyed by instance); permission rules stay.
- Navigation: `Connection` before `Catalog & permissions`; the window opens on `Connection` while no instance is
  configured.
- Canvas rows that contradict the pipe architecture (`Edge profile` select, `Session stored: Windows Credential
  Manager`, `Mode: Direct (stdio) / fallback`, `Last renewed`) are replaced; see design.md "Deviations from the
  canvas".

## Capabilities

### New Capabilities
- `connection-page`: the Manager page that sets the instance, shows and controls the sign-in of the session
  service and shows the catalog cache figures.

### Modified Capabilities
- `session-service`: requirement "Status and stop for the Manager" also accepts a forget request; new requirement
  "Forget the Edge session".
- `manager-shell`: requirement "Main window" gets the `Connection` entry and the start page rule.

## Impact

- `SnowMcp.Core`: `SessionOps.ForgetSession`, `SessionHandler`, `IEdgeHost.ForgetAsync` (`EdgeHost`, `FakeEdgeHost`),
  `ISessionControl` on `SessionSnowApi`, `SnowSettings` validation made public, `CatalogCache.Clear`.
- `SnowMcp.Manager.Core`: `ConnectionPageViewModel`, `SettingsWriter`, `JsoncEditor` (shared with the MCP clients
  page, see design D3), `CatalogPageViewModel` figure properties, `MainViewModel` navigation.
- `SnowMcp.Manager`: `ConnectionView.xaml`, `MainWindow.xaml` template, `App.xaml.cs` wiring, confirmation dialog.
- Tests: `ConnectionPageTests`, `SettingsWriterTests`, session handler and Windows process tests for the forget
  request. No new NuGet packages.
- Docs: `docs/planning.md`, `docs/development.md`, `CLAUDE.md` layout line.
