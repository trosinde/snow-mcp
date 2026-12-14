# Tasks

## 1. Update status (Manager.Core, Linux-testable)

- [x] 1.1 `UpdateSettings` reads `update.json` next to `settings.json`, defaults on missing or damaged file (D4) – verify: `UpdateServiceTests.Update_json_next_to_settings`
- [x] 1.2 `UpdateService` states and texts "Portable", "Updates: not configured", "Updates: up to date", "Update available (<version>)", "Updates: error"; portable never checks; apply only after a check (D3) – verify: `UpdateServiceTests.Portable_never_offers_updates`, `Portable_does_not_check`, `Installed_without_source`, `Up_to_date_and_available`, `Apply_only_after_check`, `Check_error_is_shown`
- [x] 1.3 `FooterViewModel`: `Version <version> · <status>`, "Update now" only after confirmation (D5) – verify: `UpdateServiceTests.Footer_follows_update_service_and_update_needs_confirmation`, `Portable_footer`

## 2. Velopack in the Manager (WPF)

- [x] 2.1 `Velopack` 1.2.161 in `Directory.Packages.props`, referenced by `SnowMcp.Manager` only – verify: `git diff main -- src/SnowMcp.Core src/SnowMcp.Server src/SnowMcp.Manager.Core/*.csproj` has no package, `python3 build/check-licenses.py SnowMcp.slnx` (Velopack MIT)
- [x] 2.2 `Program.Main` runs `VelopackApp.Build().SetArgs(args).Run()` before WPF; `Updater` with `VelopackUpdateBackend`; footer in `MainWindow.xaml` bound to `FooterViewModel` (D3, D5) – verify: `dotnet build SnowMcp.slnx` on Linux and in CI
- [x] 2.3 Installed copy: footer status and "Update now" against a local feed (`update.json` with a folder source holding a 0.1.1 build) – verify: owner, manual test on Windows after v0.1.0 – release run done (v0.1.0, v0.1.1); the manual part moved to the final manual test (docs/planning.md)

## 3. Build script and signature check

- [x] 3.1 `build/Build-Release.ps1` and `build/Test-ReleaseSignatures.ps1` copied from AzDO and renamed, manual steps removed (D1, D7) – verify: PowerShell parser reports no error; `signing-test.yml` run green on this pull request
- [x] 3.2 `signing-test.yml` runs the release script with a throwaway certificate and the patched, unsigned and foreign-signed cases (D2) – verify: check `Signed build and tamper check (Windows)` green

## 4. Release workflow

- [x] 4.1 `.github/workflows/release.yml` on `v*.*.*` and `workflow_dispatch` with `tag`: version check, PFX from secrets (regular release without PFX fails), build, SBOM + Grype gate, required assets, `gh release create` – verify: review against AzDO's `release.yml`; first real run on tag `v0.1.0` (owner)
- [x] 4.2 First release v0.1.0: setup installs without UAC to `%LOCALAPPDATA%\SnowMcp\current\`, Start menu "Snow MCP Manager", portable ZIP shows "Portable", assets complete – verify: owner after the tag run – release run done (v0.1.0, v0.1.1); the manual part moved to the final manual test (docs/planning.md)

## 5. Docs and checks

- [x] 5.1 `docs/development.md` release section, `docs/planning.md` status, `CLAUDE.md` layout and CI lines – verify: owner reads them
- [x] 5.2 Full run – verify: `dotnet build SnowMcp.slnx`, `dotnet test --solution SnowMcp.slnx`, `openspec validate --all --strict`, `python3 build/check-licenses.py SnowMcp.slnx`, CI green

## Workflow follow-up

- Manual (`Build-Manual.ps1`, PDF in the package and as asset) in its own change (D7).
- After merge and the v0.1.0 run: `openspec archive add-packaging`.
