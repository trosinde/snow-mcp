## Why

The owner wants to publish Snow MCP Manager v0.1.0. There is no installer, no portable package, no update path and
no release workflow yet; `signing-test.yml` only signs a bare Manager build. docs/planning.md ("Frame taken over
from the other servers") fixes the frame: per-user Velopack installer plus ZIP, update source and footer "Update
available" as in AzDO MCP, self-signed code signing, program folder `%LOCALAPPDATA%\SnowMcp\`.

## What Changes

- New `build/Build-Release.ps1` and `build/Test-ReleaseSignatures.ps1`, copied from AzDO MCP and renamed: build,
  test, self-contained win-x64 publish of `snow-mcp.exe` and `SnowMcp.Manager.exe`, signing, portable ZIP,
  `vpk pack` (per user, Start-menu shortcut "Snow MCP Manager"), signature check, `SHA256SUMS.txt`.
- New `.github/workflows/release.yml` (tag `v*.*.*` or manual with `tag`): build, test, sign with the repository
  secrets, SBOM and Grype gate, GitHub release with all assets.
- `signing-test.yml` runs the real release script with a throwaway certificate (as in AzDO MCP); check name
  unchanged.
- The Manager gets Velopack: `VelopackApp` at start, update check from `%APPDATA%\SnowMcp\update.json`, footer
  "Updates: up to date" / "Update available (<version>)" / "Updates: not configured", "Portable" for the ZIP,
  "Update now" only after confirmation.
- No user manual in the release yet (none exists); follow-up.

## Capabilities

### New Capabilities
- `packaging`: installer, stable server path, self-contained, portable ZIP, user data outside the program
  folder, updates and footer, build script, signed release, release workflow.

### Modified Capabilities
None.

## Impact

- `Directory.Packages.props`: `Velopack` 1.2.161 (same as AzDO MCP), referenced by `SnowMcp.Manager` (WPF)
  only. `SnowMcp.Core`, `SnowMcp.Server`, `SnowMcp.Manager.Core` get no new package.
- `SnowMcp.Manager.Core`: new `Updates/UpdateService.cs` (`UpdateSettings`, `IUpdateBackend`,
  `UpdateService`, `FooterViewModel`).
- `SnowMcp.Manager`: `Program.cs` (Velopack first), new `Updater.cs`, `MainWindow.xaml` (footer),
  `App.xaml.cs` (one line: footer data context).
- Tests: new `UpdateServiceTests`.
- Build and CI: `build/Build-Release.ps1`, `build/Test-ReleaseSignatures.ps1`, `.github/workflows/release.yml`,
  `.github/workflows/signing-test.yml`; `dotnet-tools.json` already pins `vpk` 1.2.161.
- Docs: `docs/development.md` (release), `docs/planning.md` (status), `CLAUDE.md` (layout `build/`, CI).
