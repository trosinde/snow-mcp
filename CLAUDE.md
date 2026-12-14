# Snow MCP Manager

MCP server for the ServiceNow service catalog in .NET 10 plus a WPF tray app that manages the connection, catalog
permissions, approvals and the client setup. Windows only. Template for build, CI, repository setup and docs:
`trosinde/AzDO-mcp`.

Source of truth for scope and decisions: `docs/planning.md`; on conflict it wins over this file.

## Hard rules

- The repository is public. No real instance URLs, names, ticket numbers, `sys_id`s or customer data in code, tests,
  docs or commits. Use placeholders: `https://snow.example.local`, "Max Muster".
- No admin rights, no UAC. Never write outside the user profile
  (`%LOCALAPPDATA%`, `%APPDATA%`, `%USERPROFILE%`, `HKCU`).
- User data lives in `%LOCALAPPDATA%\SnowMcpData\` – never in the program folder
  (`%LOCALAPPDATA%\SnowMcp\` is the installer root and is deleted on uninstall); settings in `%APPDATA%\SnowMcp\`.
- ServiceNow session cookies only in the Edge profile of the session service (`%LOCALAPPDATA%\SnowMcpData\EdgeProfile`),
  never read by Snow MCP; the page token only in memory inside Edge. Never elsewhere on disk, in logs, in tool
  results, in client configs, in tests or in commits.
- No new NuGet packages in `SnowMcp.Core`, `SnowMcp.Server`, `SnowMcp.Manager.Core` without asking the owner.
  Versions are pinned centrally in `Directory.Packages.props`; no `Version=` in a `.csproj`.
- stdout of `snow-mcp.exe` belongs to the MCP transport – diagnostics only to stderr.
- All ServiceNow calls go through the session service; cookies and `g_ck` never leave Edge. No Edge process may be
  left running (Job Object, idle close, orphan cleanup). Manual runs: set `SNOWMCP_DATA` and `SNOWMCP_SETTINGS`.
- `main` is changed only through pull requests.
- If a rule here conflicts with a spec under `openspec/`: stop and ask.

## Layout

| Path | What |
|---|---|
| `src/SnowMcp.Core` | settings, session protocol and handler (`Session/`), Edge driver over CDP, Job Object, orphan cleanup (`Edge/`), catalog client and cache (`Catalog/`), MCP tools and executor (`Tools/`), permission rules and resolver (`Permissions/`), approval gate (`Approval/`) (net10.0) |
| `src/SnowMcp.Server` | `snow-mcp.exe`: `--stdio` (MCP server `servicenow`), `service` (per-user session service, pipe `SnowMcp.Session.<SID>`), `check`, `approval-demo` (net10.0) |
| `src/SnowMcp.Manager.Core` | view models of the Manager, approval host on pipe `SnowMcp.Manager.<SID>` (`Approval/`), client setup and JSONC editor (`Clients/`) (net10.0, testable on Linux) |
| `src/SnowMcp.Manager` | WPF tray app `SnowMcp.Manager.exe`: pages "Connection", "Catalog & permissions", "Log" and "MCP clients", approval windows (net10.0-windows) |
| `tests/SnowMcp.Tests` | xUnit v3 on Microsoft.Testing.Platform |
| `openspec/` | specs and changes (spec-driven); read before changing behaviour |
| `docs/planning.md` | scope, decisions, open spikes (source of truth) |
| `docs/development.md` | developer docs: build, tests, workflows, repository setup |
| `docs/manual/` | user manual (English), `images/` are screenshots of the real views from `tools/Screenshots` |
| `docs/assets/` | README pictures |
| `tools/Screenshots` | dev-only WPF tool that renders the real views with placeholder data to PNG (Windows, workflow `screenshots.yml`) |
| `build/` | `Build-Release.ps1` and `Test-ReleaseSignatures.ps1` (release, spec `packaging`), `Build-Manual.ps1` + `ManualBuilder/` (manual, not in `SnowMcp.slnx`), `check-licenses.py`, `sbom.slnf`, repository setup (`Setup-Repository.ps1`, `Test-RepositorySetup.ps1`, `RepositoryState.ps1`), `signing/SnowMcp.cer` |

## Commands

```powershell
dotnet build SnowMcp.slnx
dotnet test --solution SnowMcp.slnx               # all tests (Microsoft.Testing.Platform)
openspec validate --all --strict
python3 build/check-licenses.py SnowMcp.slnx      # no GPL/AGPL dependency
pwsh ./build/Build-Manual.ps1 -SkipPdf            # manual as HTML -> artifacts/manual
dotnet run -c Release -p:Version=0.1.0 --project tools/Screenshots -- .   # re-render screenshots (Windows)
```

## CI and repository

- `ci.yml`: `Build and test (Windows)` (also builds the manual HTML), `OpenSpec validate`, `Core tests (Linux) and licences`
  (`build/check-licenses.py`). Keep these check names: the ruleset "main protection" requires the first two.
- `security.yml`: CodeQL (C#) and SCA (CycloneDX SBOM + Grype, fails on high or critical).
- `signing-test.yml`: runs `build/Build-Release.ps1` with a throwaway certificate and checks that tampered
  executables fail.
- `release.yml`: on tag `v*.*.*` (or manual with `tag`) signed setup, portable ZIP, Velopack files, SBOM, checksums,
  manual PDF as GitHub release. Only the owner tags.
- `screenshots.yml`: renders the manual and README pictures on Windows when the Manager changes (artifact `screenshots`).
- Repository state as code: `build/RepositoryState.ps1`, applied by `build/Setup-Repository.ps1` and audited by
  `build/Test-RepositorySetup.ps1` (or `/setup-repository`). Owner only, local session with `gh` admin rights;
  cloud sessions cannot set rulesets or secrets.

The whole solution also builds on Linux (`EnableWindowsTargeting`); the WPF app runs only on Windows.

## Conventions

- C# 14, nullable on, warnings are errors; .NET analyzers `latest-recommended` and code style from `.editorconfig`
  are enforced in the build. Suppress a rule only in `.editorconfig`, with a reason.
- Everything in English: user-facing strings, server messages, docs, code and commits.
- Small thematic commits, English messages. Work spec-driven: `/opsx:propose`, `/opsx:apply`, `/opsx:archive`.
