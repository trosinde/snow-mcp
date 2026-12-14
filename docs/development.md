# Development

## Requirements

| Tool | Version / note |
|---|---|
| Windows | x64. The WPF app and the signing can only be run and checked on Windows. |
| .NET SDK | as in [`global.json`](../global.json) (10.0.403 or a newer feature band; needed for `SnowMcp.slnx`). |
| PowerShell | 7 (`pwsh`) for the scripts in `build/` |
| Node.js | 22, only for `openspec validate` |
| Python | 3, only for `build/check-licenses.py` |
| GitHub CLI | `gh`, only for the repository setup (owner) |
| Git | – |

## Build and test

```powershell
dotnet restore SnowMcp.slnx
dotnet build SnowMcp.slnx -c Release
dotnet test --solution SnowMcp.slnx -c Release
openspec validate --all --strict
python3 build/check-licenses.py SnowMcp.slnx   # no GPL/AGPL dependency
```

The tests (xUnit v3) run through Microsoft.Testing.Platform (`global.json`); they need neither a ServiceNow instance
nor admin rights. `dotnet run --project tests/SnowMcp.Tests` runs the same tests. `Directory.Build.props` turns on
the .NET analyzers (`latest-recommended`) and the code style rules of `.editorconfig`; every finding breaks the
build. Rules are suppressed only in `.editorconfig`, with a reason. `EnableWindowsTargeting` is set, so the whole
solution also builds on Linux or WSL with a Linux SDK; do not mix the Windows and the Linux SDK in the same clone
(they overwrite each other's `obj/`).

## Session service

ServiceNow accepts the user's session only from inside Edge (spike 2), so every ServiceNow call goes through one
background process per Windows user: `snow-mcp.exe service`. It owns one hidden Edge with its own profile folder
`%LOCALAPPDATA%\SnowMcpData\EdgeProfile`, drives it over the Chrome DevTools protocol (`SnowMcp.Core/Edge`) and runs
each call as `fetch` inside the instance page; the token `g_ck` is read inside the page and never leaves Edge.
`snow-mcp.exe` connects to the per-user pipe `SnowMcp.Session.<SID>` and starts the service when it is not running.

| Rule | Value |
|---|---|
| Allowed calls | `GET` and `POST` below `/api/` on the configured instance |
| Edge closed | 10 min after the last call, on "Stop Edge" (pipe `stopEdge`), when the service ends |
| Forget | pipe `forgetSession`: closes Edge, ends `msedge.exe` with the profile folder and deletes `EdgeProfile`; calls wait until it is gone |
| Service ends | 30 s after the last client disconnected |
| Leftovers | Edge runs in a Job Object (kill on close); on start, `msedge.exe` with the service's profile folder is ended |
| Log | `%LOCALAPPDATA%\SnowMcpData\logs\service-<date>.log`: operation, method, path without query, status, duration |

The instance comes from `%APPDATA%\SnowMcp\settings.json`; the Manager's Connection page writes it, or edit it by hand:

```json
{ "instanceUrl": "https://snow.example.local", "portalPath": "sp" }
```

Check the connection (prints `Connected to <host>.` or the error, to stderr):

```powershell
snow-mcp.exe check
```

For manual runs and tests, environment variables keep the real profile untouched: `SNOWMCP_DATA` (data folder),
`SNOWMCP_SETTINGS` (settings file), `SNOWMCP_INSTANCE` (suffix of pipe and mutex name, so parallel services do not
meet). The `testing` section of the settings file (`allowLoopbackHttp`, `signInGraceSeconds`, `signInTimeoutSeconds`,
`idleSeconds`, `lastClientSeconds`) is for automated tests only.

The tests in `EdgeSessionTests`, `ServiceProcessTests`, `McpProcessTests`, `JobObjectTests` and `OrphanCleanerTests`
start the real Edge against a local fake instance (`FakeInstance`); they run on Windows and are skipped on Linux.

## MCP server

`snow-mcp.exe --stdio` is the MCP server `servicenow` (package `ModelContextProtocol`, mapping in
`SnowMcp.Server/McpSetup.cs`). Tools, argument checks and answers live in `SnowMcp.Core/Tools`, the ServiceNow calls
in `SnowMcp.Core/Catalog`; both are platform-free and tested on Linux with a fake `ISnowApi` and the anonymised
fixtures in `tests/SnowMcp.Tests/Fixtures/Catalog`.

| Tool | What |
|---|---|
| `snow_search_items` | server-side search (`/api/sn_sc/servicecatalog/items?sysparm_text=`), `limit` 1–50, `offset` |
| `snow_list_categories` | catalogs with top-level categories; a catalog's top-level categories; a category's subcategories and 50 items per page |
| `snow_get_item` | item details as plain text and its form variables |
| `snow_order_item` | orders one item with checked variables (`order_now`, quantity 1); Read and Order rules, Ask opens the approval window; the only tool that writes |
| `snow_get_request` | one own request by REQ or RITM number or `sys_id`, with items and their ServiceNow approvals |
| `snow_list_my_requests` | own requests, open by default (`include_closed`), paged |
| `snow_find_user` | at most 10 active people by name or e-mail start, for reference variables; "People lookup" setting |
| `snow_list_my_approvals` | approvals waiting for the user, own and delegated (`sys_user_delegate`), with catalog details, form values (masked fields left out) and an Approve/Reject link; `since` (date or UTC time), paged; "Approvals" setting; never approves or rejects |

Every item, category and request carries `url` into the portal (`portalPath`, default `sp`). Tool arguments are checked before
any call (`sys_id` = 32 hex characters, no unknown arguments) and reach ServiceNow only as URL-encoded query values.
The server keeps one pipe connection to the session service while it runs.

Ordering (`SnowMcp.Core/Tools/OrderTools.cs`): the item is read and placed in the catalog, its variables are checked
against the form (`Catalog/VariableCheck.cs`), then the Order rule decides: Blocked refuses, Ask asks Snow MCP Manager,
Allowed orders. `order_now` is the only POST and is never repeated: when the answer is lost the tool says so and points
to `snow_list_my_requests`. Values from tool arguments reach an encoded query (`sysparm_query`) only after a strict
format check (request numbers, `sys_id`s, people search text); form values go only into the JSON body.

| File | Content |
|---|---|
| `%LOCALAPPDATA%\SnowMcpData\catalog-cache.json` | catalogs, categories and items that were loaded or found (metadata only, at most 20 000 items); written under a named mutex, a damaged file is moved to `.bad` |
| `%LOCALAPPDATA%\SnowMcpData\logs\calls-<yyyyMMdd>.jsonl` | one JSON line per tool call (see "Tool call log"); never search terms, form values or people |

Register the server with the Manager page "MCP clients" (see [MCP clients](#mcp-clients)) or by hand, for example in
Claude Code:

```powershell
claude mcp add servicenow -- "C:\path\to\snow-mcp.exe" --stdio
```

## Permissions and approvals

Rules live in `%APPDATA%\SnowMcp\permissions.json` (next to `settings.json`), written only by the Manager page
"Catalog & permissions" and read by every server on each tool call (`SnowMcp.Core/Permissions`).

```json
{
  "catalogs":   { "<sys_id>": { "read": "Blocked" } },
  "categories": { "<sys_id>": { "read": "Allowed", "order": "Ask" } },
  "items":      { "<sys_id>": { "order": "Allowed" } },
  "peopleLookup": "Allowed",
  "approvals": "Allowed"
}
```

- Read is `Allowed` or `Blocked` on catalog, category and item; Order is `Blocked` or `Ask` on a category and
  `Blocked`, `Ask` or `Allowed` on an item. Default: Read Allowed, Order Blocked.
- The deepest level that is set wins (item, then the category chain up to the top, then the catalog). An item in
  several categories gets the strictest path. Read Blocked also blocks Order.
- The place of an item comes from the catalog cache and the call results (`CatalogTree`). Unknown place: if any
  category has Read Blocked and the item has no own Read rule, the item is hidden (fail closed).
- Hidden entries are left out of every answer; a hidden item or category is reported as not found.
- A damaged file blocks every tool call with a message that names the file.

Orders that resolve to Ask go to the Manager over the per-user pipe `SnowMcp.Manager.<SID>` (JSON lines:
`register`, `approve-request`, `approve-cancel`, `approve-response`, `show`; `SnowMcp.Core/Approval`,
`SnowMcp.Manager.Core/Approval`). The server never starts the Manager. No answer within 2 minutes denies; closing
the window denies; there is no "Always allow".

Try the approval window without ordering anything:

```powershell
SnowMcp.Manager.exe          # one instance per user; a second start only shows the window
snow-mcp.exe approval-demo   # "Sample item" for "Max Muster"; prints Approved. (exit 0) or the outcome (exit 1)
```

`testing.approvalSeconds` in `settings.json` shortens the 2 minutes for tests.

## Connection page

The Manager page `Connection` (`SnowMcp.Manager.Core/ViewModels/ConnectionPageViewModel.cs`) sets the instance and
controls the session service:

- `Connect & load catalog` checks the URL and portal path with the service's own rules (`SnowSettings.ParseInstance`,
  `IsPortalPath`), writes only `instanceUrl` and `portalPath` into `settings.json` (`Settings/SettingsWriter.cs` with
  `JsoncEditor`: comments, order and other keys stay; a broken file is not touched), tests the sign-in and loads
  catalogs and top-level categories. A new instance host empties the catalog cache; permission rules stay.
- `Test connection` reads `/api/now/ui/user/current_user` (`SessionPaths.CurrentUser`, as `check`). The user's display
  name is shown on the page only; it is never logged or written.
- The status pill and rows come from the pipe `status` request, every 5 s while the page is shown; a status request
  never starts the service (`ISessionControl` on `SessionSnowApi`).
- `Sign in again` sends `stopEdge` and tests again; Edge starts with the stored session.
- `Sign out & forget session` sends `forgetSession`: the service deletes its Edge profile, so the cookies of Snow MCP
  are gone and the next call signs in from scratch (MFA may ask once). It does not end the session on the ServiceNow
  server (there is no `/api/` logout; it expires there), and it does not touch the user's normal Edge profile, the
  Windows or company account, the catalog cache, the log, `permissions.json` or `settings.json`.

## Tool call log

Every tool call, also one refused before the tool runs, appends one JSON object on one line to
`%LOCALAPPDATA%\SnowMcpData\logs\calls-<yyyyMMdd>.jsonl` (UTC date; `SnowMcp.Core/Tools/ToolLog.cs`). It replaces the
text file `server-<date>.log` of earlier builds, which is no longer written or read.

```json
{"time":"2026-12-14T08:05:12.345Z","tool":"snow_order_item","client":"Claude Code","result":"ordered","error":null,"results":1,"ms":41230,"sys_id":"<item>","rule":"Ask, inherited from the category Software","asked":true,"request":"REQ0010001","request_sys_id":"<request>"}
```

- Always present: `time`, `tool`, `client` (or `null`), `result`, `error` (or `null`), `results`, `ms`. Only when
  set: `sys_id` (item or request), `rule` (order rule), `asked` (went through the approval window), `request` and
  `request_sys_id` (placed order).
- `result`: `ok`, `ordered`, `denied` (denied or window closed), `timed out`, `blocked` (Order Blocked or the
  tool's setting Blocked), `refused` (form not valid, not orderable, refused by ServiceNow), `error` (anything else:
  bad argument, no instance, Manager not running, session failure, outcome unknown).
- Several server processes write the same file: each line is written in one exclusive append, retried for about
  0.5 s on a sharing violation; a log that cannot be written never fails the call.
- Retention: `calls-`, `server-` and `service-` files with a date older than 30 days are deleted by
  `snow-mcp.exe --stdio` at start and by the Manager at start and once a day (`ToolLogRetention`); other files
  and files in use stay. Fixed 30 days, no setting.
- The Manager page "Log" reads the files of the last 30 days (`ToolCallLogReader`, per-file offsets) and polls once a
  second only while the page is shown; `Export` writes the shown rows as CSV (`ToolCallCsv`).

## MCP clients

The Manager page "MCP clients" (`SnowMcp.Manager.Core/Clients`, `ViewModels/ClientsViewModel.cs`,
`Views/ClientsView.xaml`) is a copy of AzDO MCP's client page (AzDO-mcp #7, `a91f09b`), renamed. It has one card per
tool (Claude, GitHub Copilot, OpenCode) with a CLI | Desktop toggle, OpenCode with Windows | WSL. Every entry uses the
server name `servicenow` and `snow-mcp.exe --stdio`; entries and setup prompts never contain the instance URL, cookies
or tokens. Program path: `%LOCALAPPDATA%\SnowMcp\current\snow-mcp.exe` when installed, otherwise the folder of the
running Manager (portable).

| Client | File written | Entry |
|---|---|---|
| Claude Code | none: "Run" / "Copy command" `claude mcp add --scope user servicenow -- "<exe>" --stdio` | detected in `%USERPROFILE%\.claude.json` |
| Claude Desktop | `%APPDATA%\Claude\claude_desktop_config.json` | `mcpServers` → `servicenow` |
| Copilot CLI | `%USERPROFILE%\.copilot\mcp-config.json` | `mcpServers` → `servicenow` |
| VS Code | `%APPDATA%\Code\User\mcp.json`, or `.vscode\mcp.json` of a workspace folder inside `%USERPROFILE%` | `servers` → `servicenow` |
| OpenCode | `%USERPROFILE%\.config\opencode\opencode.jsonc` (or `opencode.json`) | 1.x: `mcp` → `servicenow`, 2.x: `mcp` → `servers` → `servicenow` |

The Manager changes only its own entry and keeps comments and everything else (`JsoncEditor`). Before changing an
existing file it copies it to `<file>.snow-mcp-backup-<yyyyMMddHHmmss>` (local time) and replaces the file through
`<file>.snow-mcp-tmp`; a file that is not valid JSON/JSONC is not written ("File faulty"). There is no "Remove entry".
Manual runs of the Manager write into your real client files; the backup keeps the previous version.

## Workflows

| Workflow | Trigger | Jobs and result |
|---|---|---|
| [CI](../.github/workflows/ci.yml) | push to `main`, pull request, manual | `Build and test (Windows)`: restore, build (warnings as errors), tests, failed tests as annotations, artifact `test-results-Windows`, manual as HTML (artifact `manual-html`). `OpenSpec validate`: `openspec validate --all --strict`. Both are required checks for `main`. `Core tests (Linux) and licences`: build and tests on Linux, `build/check-licenses.py`. |
| [Security](../.github/workflows/security.yml) | push to `main`, pull request, weekly, manual | `CodeQL (C#)` and `SCA (dependencies)`: CycloneDX SBOM of `build/sbom.slnf`, Grype scan, fails on high or critical. Not required by the ruleset. |
| [Signing test](../.github/workflows/signing-test.yml) | pull request that changes `src/SnowMcp.Manager`, `Directory.Packages.props`, the release scripts or workflows, or `dotnet-tools.json`; manual | runs `build/Build-Release.ps1` with a self-signed test certificate (trusted only on the runner) and checks that a patched, an unsigned and a foreign-signed executable in the portable ZIP fail `build/Test-ReleaseSignatures.ps1`. Publishes nothing, needs no secret. |
| [Release](../.github/workflows/release.yml) | tag `v*.*.*`; manual with an existing `tag` | builds, tests, signs with `SIGNING_PFX_BASE64` / `SIGNING_PFX_PASSWORD` (a regular release without them fails), SBOM + Grype (fails on high or critical), GitHub release with all assets (the manual PDF is required). |
| [Screenshots](../.github/workflows/screenshots.yml) | pull request that changes `src/SnowMcp.Manager`, `src/SnowMcp.Manager.Core`, `tools/Screenshots` or the workflow; manual | `Render screenshots (Windows)`: renders the manual and README pictures from the real views (see [Screenshots](#screenshots)), artifact `screenshots`. Commits nothing; not required. |

## Release

Spec `packaging` (change `add-packaging`). A release is a tag on `main`:

```bash
git tag v0.1.0 && git push origin v0.1.0     # starts the workflow "Release"
```

`build/Build-Release.ps1 -Version <x.y.z>` (Windows only; same script locally and in CI) restores, builds, tests,
publishes `snow-mcp.exe` and `SnowMcp.Manager.exe` self-contained (win-x64) into `artifacts/pack`, signs both
(`-PfxPath`/`-PfxPassword` or `-CertificateThumbprint`; unsigned with a warning otherwise), zips the portable
package, runs `vpk pack` (pinned in `dotnet-tools.json`) and checks the signatures with
`build/Test-ReleaseSignatures.ps1`. Release assets:

| Asset | What |
|---|---|
| `SnowMcp-win-Setup.exe` | per-user installer, no UAC: `%LOCALAPPDATA%\SnowMcp\current\`, Start menu "Snow MCP Manager" |
| `SnowMcp-<version>-portable.zip` | Manager and server without `Update.exe`; footer "Portable", no updates |
| `SnowMcp-<version>-full.nupkg`, `RELEASES`, `releases.win.json`, `assets.win.json` | Velopack update files |
| `SnowMcp-Manual-<version>.pdf` | user manual (also in the package as `SnowMcp-Manual.pdf`) |
| `SnowMcp-<version>-sbom.cdx.json` | CycloneDX SBOM of the release build |
| `SHA256SUMS.txt` | SHA-256 of every asset |

The installed server path `%LOCALAPPDATA%\SnowMcp\current\snow-mcp.exe` stays the same across updates. Data
(`%LOCALAPPDATA%\SnowMcpData\`) and settings (`%APPDATA%\SnowMcp\`) are outside the program folder and survive
updates and uninstall.

Updates: the installed Manager reads `%APPDATA%\SnowMcp\update.json` (no feed is built in) and checks at start:

```json
{ "source": "github:trosinde/snow-mcp", "checkOnStart": true }
```

`source` can also be an https folder or a local or UNC folder with the Velopack files. Footer: `Version <v> ·
Updates: up to date`, `Update available (<v>)` (link, asks with "Update now"), `Updates: not configured`,
`Updates: error`, or `Portable`.

## User manual

The user manual is Markdown in [`docs/manual/`](manual/index.md): `index.md` (title page and contents) and the chapters
`NN-name.md`, English, with pictures from `docs/manual/images/`. Quote UI texts and messages exactly as the program shows
them (specs and code constants), and use placeholders only. `build/Build-Manual.ps1` turns it into one document
(`build/ManualBuilder`, Markdig; a build tool, not in `SnowMcp.slnx`, not shipped):

```powershell
pwsh ./build/Build-Manual.ps1 -SkipPdf      # HTML only, any OS -> artifacts/manual/SnowMcp-Manual.html
pwsh ./build/Build-Manual.ps1               # HTML and PDF (Windows, headless Edge with a temporary profile)
```

The HTML has a title page, a table of contents, a page break per chapter and the pictures embedded; a missing picture
becomes a visible placeholder. CI builds the HTML on every pull request; `Build-Release.ps1` builds the PDF, puts it
into the package as `SnowMcp-Manual.pdf` and next to the setup as `SnowMcp-Manual-<version>.pdf`.

## Screenshots

The pictures in `docs/manual/images/` and `docs/assets/` (README) are rendered from the real WPF views by the dev tool
`tools/Screenshots` (not in `SnowMcp.slnx`, no NuGet package). It builds the Manager's view models as `App.xaml.cs`
does, on a temporary profile, with an in-memory ServiceNow and session service (`FakeSnow`) and placeholder data only
(`https://snow.example.local`, “Max Muster”, `REQ0010001`, `sys_id`s like `a0000000000000000000000000000001`); no
pipe, Edge or network is used, and the temporary profile path is shown as `C:\Users\max.muster`. WPF renders only on
Windows: the workflow `Screenshots` runs it for every pull request that changes the Manager and uploads the artifact
`screenshots`. Download it (`gh run download <run> -n screenshots`), look at every picture for real data and commit
the files. Locally on Windows:

```powershell
dotnet run -c Release -p:Version=0.1.0 --project tools/Screenshots -- .
```

The file names are fixed; [`docs/manual/images/README.md`](manual/images/README.md) lists them.

## Repository setup

The GitHub settings of the repository are code: `build/RepositoryState.ps1` holds the desired state (settings,
security features, Actions settings, ruleset "main protection"), `build/Setup-Repository.ps1` applies it and
`build/Test-RepositorySetup.ps1` audits it read-only. Only the owner runs them, locally, with `gh` admin rights; the
Claude Code command `/setup-repository` walks through it.

```powershell
pwsh ./build/Setup-Repository.ps1 -WhatIf          # dry run, no write request
pwsh ./build/Setup-Repository.ps1                  # apply, create or reuse the signing certificate, audit
pwsh ./build/Test-RepositorySetup.ps1              # audit only: one OK/DIFF line per setting, exit code 1 on DIFF
```

| Parameter of `Setup-Repository.ps1` | Meaning |
|---|---|
| `-Repository` | default `trosinde/snow-mcp` |
| `-SkipSigning` | GitHub settings only |
| `-SigningOnly` | certificate and secrets only |
| `-RenewCertificate` | create a new certificate and overwrite the secrets |

The signing certificate `CN=Snow MCP Manager` (RSA 3072, SHA-256, 3 years) is created in memory. Its PFX and a
random password go to the secrets `SIGNING_PFX_BASE64` and `SIGNING_PFX_PASSWORD` through stdin of
`gh secret set`; only the public part is written, to `build/signing/SnowMcp.cer`. Nothing is put into a certificate
store, no PFX is written to disk.

## Project layout

```text
src/
  SnowMcp.Core/           settings, session (Session/), Edge driver (Edge/), catalog (Catalog/), tools (Tools/),
                          rules (Permissions/), approval gate (Approval/) (net10.0)
  SnowMcp.Server/         snow-mcp.exe: MCP server "servicenow", session service, check, approval-demo (net10.0)
  SnowMcp.Manager.Core/   view models and services of the Manager (net10.0, testable)
  SnowMcp.Manager/        WPF tray app SnowMcp.Manager.exe (net10.0-windows)
tests/
  SnowMcp.Tests/          xUnit v3 (Microsoft.Testing.Platform)
build/
  RepositoryState.ps1     desired GitHub repository state
  Setup-Repository.ps1    applies it, creates the signing certificate
  Test-RepositorySetup.ps1  read-only audit
  check-licenses.py       no GPL/AGPL dependency
  sbom.slnf               shipped projects for the SBOM
  Build-Release.ps1       release build: test, publish, sign, portable ZIP, Velopack setup
  Test-ReleaseSignatures.ps1  signature check of the release output
  Build-Manual.ps1        user manual as HTML and PDF (ManualBuilder/, not in SnowMcp.slnx)
  signing/SnowMcp.cer     public part of the signing certificate
tools/
  Screenshots/            renders the manual and README pictures from the real views (Windows, not shipped)
docs/
  planning.md             scope and decisions (source of truth)
  development.md          this document
  manual/                 user manual (English); images/ are screenshots of the real views
  assets/                 README pictures
openspec/                 requirements, decisions, tasks (spec-driven)
```

## Way of working: spec-driven with OpenSpec

Every feature starts as a requirement with scenarios, not as code.

1. Create a change in `openspec/changes/<change>/`: `proposal.md`, `design.md`, `tasks.md` and the spec deltas in
   `specs/`.
2. `openspec validate --all --strict` must pass.
3. Implement the tasks from `tasks.md` and tick them off, at least one automated test per requirement.
4. After merging, archive the change (`openspec/changes/archive/`); the specs in `openspec/specs/` then describe the
   current state.

If a rule in [`CLAUDE.md`](../CLAUDE.md) contradicts a spec: stop and ask the owner.

## Conventions

- C# 14, nullable on, warnings are errors. Package versions centrally in `Directory.Packages.props`.
- Everything in English: code, comments, commits, user interface, server messages and documentation.
- No real instance URLs, names, ticket numbers, `sys_id`s or customer data – placeholders
  `https://snow.example.local`, “Max Muster”.

## Contributing

See [CONTRIBUTING.md](../CONTRIBUTING.md). Please report vulnerabilities only as described in
[SECURITY.md](../SECURITY.md).
