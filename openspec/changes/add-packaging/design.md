## Context

AzDO MCP ships the same frame: `build/Build-Release.ps1`, `build/Test-ReleaseSignatures.ps1`,
`.github/workflows/release.yml`, `signing-test.yml` and a Velopack bootstrap in its Manager (`Program.cs`,
`Updater.cs`, `UpdateService`, footer in `MainViewModel`). Snow MCP already has the signing certificate
(`build/signing/SnowMcp.cer`, secrets `SIGNING_PFX_BASE64` and `SIGNING_PFX_PASSWORD`), `vpk` 1.2.161 in
`dotnet-tools.json`, `build/sbom.slnf` (Server and Manager) and a version from `-p:Version=<tag>`
(`Directory.Build.props`). The MCP clients page (`add-client-setup`, PR #26, in parallel) writes
`%LOCALAPPDATA%\SnowMcp\current\snow-mcp.exe` into client configs when the Manager runs from that folder.

## Goals / Non-Goals

**Goals:** a signed v0.1.0 release with setup, portable ZIP, Velopack update files, SBOM and checksums from one
tag push; the Manager shows its update status and installs an update only after confirmation.

**Non-Goals:** a user manual or README rewrite (no manual exists yet); a built-in update feed; autostart; a
Manager-to-server exit channel; changes to `SnowMcp.Core`, `SnowMcp.Server` or the client page.

## Decisions

### D1 Copy AzDO's scripts and workflows and rename
`AzdoMcp` -> `SnowMcp`, `azdo-mcp.exe` -> `snow-mcp.exe`, "AzDO MCP Manager" -> "Snow MCP Manager". Same steps,
same signing (PFX imported into `Cert:\CurrentUser\My` for the build, removed in `finally`; password as
`SecureString`), same Velopack call (`--packId SnowMcp`, `--shortcuts StartMenuRoot`, `--mainExe
SnowMcp.Manager.exe`). Velopack installs to `%LOCALAPPDATA%\<packId>\current`, which gives the stable path
`%LOCALAPPDATA%\SnowMcp\current\snow-mcp.exe` the client page relies on. Velopack's own
`SnowMcp-win-Portable.zip` is deleted (it contains `Update.exe`); our `SnowMcp-<Version>-portable.zip` is the
plain pack folder. Why copy: the family keeps one release path; differences would cost every later fix twice.

### D2 Signing test runs the real release script
`signing-test.yml` is replaced by AzDO's version: `Build-Release.ps1 -Version 0.0.1-signingtest` with a throwaway
certificate, then patched, unsigned and foreign-signed `snow-mcp.exe` / `SnowMcp.Manager.exe` in a copy of the
portable ZIP must fail `Test-ReleaseSignatures.ps1` and name the file. This also proves on every relevant pull
request that publish, `vpk pack` and the signature check work on Windows, before the first tag. The job name
`Signed build and tamper check (Windows)` stays.

### D3 Update service in Manager.Core, Velopack only in the WPF project
`UpdateService` (states and footer texts), `IUpdateBackend`, `UpdateSettings` and `FooterViewModel` live in
`SnowMcp.Manager.Core` (no package, Linux-testable). `VelopackUpdateBackend` and `Updater` live in
`SnowMcp.Manager`, the only project that references `Velopack`. Portable detection reuses the client page's `ManagerEnvironment.IsInstalled` (the Manager runs from
`%LOCALAPPDATA%\SnowMcp\current`), so footer and client configs never disagree; the portable ZIP and a developer
build count as portable.

### D4 Update source in `%APPDATA%\SnowMcp\update.json`
Same file and fields as AzDO (`source`: https URL, local or UNC folder, or `github:owner/repo`; `checkOnStart`,
default true), but next to `settings.json` because settings live in `%APPDATA%\SnowMcp\`. No feed is built in,
like AzDO; an installed copy without the file shows "Updates: not configured". For this public repository the
owner can put `{ "source": "github:trosinde/snow-mcp" }` there. Damaged or unreadable file -> defaults.

### D5 Footer as its own view model
The footer binds to `FooterViewModel` (`MainWindow.xaml` element `Footer`, data context set in `App.xaml.cs`)
instead of new members on `MainViewModel`, which the parallel client page change edits. Text:
`Version <version> · <status>`; when an update is available the text is a link that asks
"Install version <v>? … The Manager restarts afterwards." with the button "Update now".

### D6 Running servers during an update
AzDO asks its servers to exit over its Manager pipe; Snow MCP has no such channel. Velopack's `Update.exe` is expected to stop
processes running from the program folder before it swaps `current` (session service, `--stdio` servers); the
session service's Job Object closes its Edge with it. The confirmation says so. To check on the first real update
(0.1.0 -> 0.1.1): no `msedge.exe` with the Snow MCP profile is left and the clients reconnect.

### D7 Manual
Snow MCP has no user manual (`docs/manual` does not exist), so AzDO's `Build-Manual.ps1` / `ManualBuilder` and the
`SnowMcp-Manual-<Version>.pdf` asset are left out; the release workflow does not require a manual asset.
Follow-up change: write the manual and add `Build-Manual.ps1`, the PDF in the pack folder and the asset.

## Risks / Trade-offs

- [Self-signed certificate] Windows SmartScreen warns on first start -> documented; the public part is in
  `build/signing/SnowMcp.cer` for users who want to trust it.
- [No built-in feed] installed copies do not update until `update.json` exists -> documented in
  `docs/development.md`; a default feed is a later owner decision.
- [Only Windows CI can run packaging] Linux checks cover code and tests only -> `signing-test.yml` runs the full
  script on pull requests that touch packaging.
