Template for every copied file: `trosinde/AzDO-mcp`, branch `main`. Rename as in design D1.

## 1. Build frame (branch `change/setup-repository`)

- [x] 1.1 Copy and rename `global.json`, `Directory.Build.props`, `Directory.Packages.props`, `.editorconfig`, `.gitattributes`, `.gitignore`, `dotnet-tools.json` – verify: files exist, `grep -ri azdo` finds nothing in them
- [x] 1.2 Create `SnowMcp.slnx` with `src/SnowMcp.Core`, `src/SnowMcp.Server`, `src/SnowMcp.Manager.Core` (net10.0), `src/SnowMcp.Manager` (net10.0-windows, WPF, empty tray app) and `tests/SnowMcp.Tests` (xUnit v3, Microsoft.Testing.Platform, one smoke test) – verify: `dotnet build SnowMcp.slnx` and `dotnet test --solution SnowMcp.slnx` pass on Windows; Core, Server, Manager.Core and tests build on Linux
- [x] 1.3 Package versions only in `Directory.Packages.props`, same versions as the template – verify: no `Version=` in any `.csproj`

## 2. CI

- [x] 2.1 Copy `.github/workflows/ci.yml` with the jobs `Build and test (Windows)`, `OpenSpec validate`, `Core tests (Linux) and licences`; no coverage gate yet, no manual build – verify: all three jobs green on the pull request
- [x] 2.2 Copy `build/check-licenses.py` – verify: Linux job runs it and passes
- [x] 2.3 Copy `.github/workflows/security.yml` and `.github/dependabot.yml` – verify: workflow runs green on the pull request
- [x] 2.4 Copy `.github/pull_request_template.md`

## 3. Repository setup as code

- [x] 3.1 Copy and rename `build/RepositoryState.ps1`, `build/Setup-Repository.ps1`, `build/Test-RepositorySetup.ps1`; remove the AzDO-only step that extracts the certificate from an existing release – verify: `pwsh ./build/Test-RepositorySetup.ps1 -?` shows help; `grep -ri azdo build/` finds nothing
- [ ] 3.2 Copy `.claude/commands/setup-repository.md` and rewrite it for a first setup: no existing release, certificate created by the script – verify: owner reads it
- [x] 3.3 Copy `.github/workflows/signing-test.yml`, adapted to the skeleton (signs `SnowMcp.Manager.exe` with a throwaway certificate, tamper check) – verify: green on the pull request

## 4. Repository files

- [ ] 4.1 `CLAUDE.md` from the template: hard rules for Snow MCP (no admin rights, data folder `%LOCALAPPDATA%\SnowMcpData\`, session values only in the Windows Credential Manager and never in logs, tool results, tests or commits, placeholders `https://snow.example.local` and "Max Muster", no new packages without asking, stdout belongs to MCP), layout, commands, CI; points to `docs/planning.md` as source of truth – verify: owner reads it
- [x] 4.2 `LICENSE` (MIT), `SECURITY.md` (section "Release signing" with placeholders), `CONTRIBUTING.md`, `docs/development.md` (build, test, repository setup) – verify: files exist, links work
- [x] 4.3 README: keep the user's view, add a short "Development" link to `docs/development.md`

## 5. Close

- [x] 5.1 `openspec validate --all --strict` – verify: passes locally and in CI
- [x] 5.2 `grep -riE "azdo|azure devops|\bPAT\b|dpapi" --exclude-dir=.git --exclude-dir=openspec .` finds nothing that does not belong to Snow MCP
- [ ] 5.3 Pull request, all checks green, owner review and squash merge
- [x] 5.4 Owner, local Claude Code with `gh` admin rights: `/setup-repository` → `Setup-Repository.ps1 -WhatIf`, then apply; `Test-RepositorySetup.ps1` all `OK`; public certificate and thumbprint committed through a pull request
- [ ] 5.5 After 5.4: `openspec archive setup-repository`
