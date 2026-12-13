## Why

`trosinde/snow-mcp` is empty apart from the README and the planning documents. Before any feature work, the repository
needs the same frame as the other MCP servers: build, CI checks, repository hardening and signing, set up and audited as
code. This does not depend on the open spikes (session, approvals), so it can run now, in parallel.

## What Changes

- Build frame copied from `trosinde/AzDO-mcp` and renamed: `global.json`, `SnowMcp.slnx`, `Directory.Build.props`,
  `Directory.Packages.props`, `.editorconfig`, `.gitattributes`, `.gitignore`, `dotnet-tools.json`.
- Empty project skeleton that builds and has one passing test: `src/SnowMcp.Core`, `src/SnowMcp.Server`,
  `src/SnowMcp.Manager.Core`, `src/SnowMcp.Manager`, `tests/SnowMcp.Tests`. No ServiceNow code yet.
- CI as in AzDO MCP with the same check names: `Build and test (Windows)`, `OpenSpec validate`,
  `Core tests (Linux) and licences`; `security.yml`, `dependabot.yml`.
- Repository setup as code: `build/RepositoryState.ps1`, `build/Setup-Repository.ps1`,
  `build/Test-RepositorySetup.ps1`, command `/setup-repository`.
- Own self-signed code signing certificate `CN=Snow MCP Manager`, secrets `SIGNING_PFX_BASE64` and
  `SIGNING_PFX_PASSWORD`, public part `build/signing/SnowMcp.cer`; `signing-test.yml`.
- Repository files: `CLAUDE.md`, `LICENSE` (MIT), `SECURITY.md`, `CONTRIBUTING.md`, PR template, `docs/development.md`.

## Capabilities

### New Capabilities
- `repository-setup`: desired GitHub repository state, build frame and CI checks, applied and audited by script.

## Impact

- New files only; the planning documents stay as they are.
- The owner runs the setup script once locally (admin rights through `gh`); after that `main` accepts changes only
  through pull requests with green checks.

## Out of scope

- Release build, Velopack packaging, manual builder and `release.yml` (own change, after the architecture decision).
- Any ServiceNow feature, UI view or MCP tool.
- The coverage gate: it starts with the first real code in `SnowMcp.Core` (own change).
