## Why

The README has nine lines and there is no user manual. docs/planning.md ("Frame taken over from the other servers")
asks for a manual in the release output and a README from the user's view, in the style of AzDO MCP. Users and IT
need to know how to install Snow MCP Manager, connect it to their instance, set the catalog rules, connect their
assistant and what happens with their data – with pictures of the real program.

## What Changes

- New `docs/manual/` (English): `index.md` and eleven chapters – overview, requirements, installation, connection
  and sign-in, catalog and permissions, MCP clients, tools, log and data, messages and troubleshooting, update and
  uninstall, reference – with screenshots from `docs/manual/images/`.
- New `tools/Screenshots` (copied from AzDO MCP and adapted, not in `SnowMcp.slnx`, no NuGet package): renders the
  real Manager views with placeholder data only to `docs/manual/images/*.png` and `docs/assets/*.png`.
- New workflow `.github/workflows/screenshots.yml`: runs the tool on a Windows runner for pull requests that change
  the Manager or the tool and uploads the pictures as artifact `screenshots`.
- New `build/Build-Manual.ps1` and `build/ManualBuilder` (copied from AzDO MCP and renamed): the manual as one HTML
  (any OS) and PDF (Windows, headless Edge). `ManualBuilder` references `Markdig`, pinned in
  `Directory.Packages.props` and used by no shipped project.
- The manual ships: `build/Build-Release.ps1` puts `SnowMcp-Manual.pdf` into the package (setup and portable ZIP) and
  `SnowMcp-Manual-<version>.pdf` into the release output; `release.yml` requires it as an asset; CI builds the HTML in
  `Build and test (Windows)` (check name unchanged).
- Fix found while rendering: the approval window's rows `Catalog`, `Rule`, `Ordered as` and `Price` were empty (value
  tuples cannot be bound in WPF); `ApprovalViewModel.Rows` now holds `FormValue` records.
- `README.md` rewritten from the user's view: what it does, hero screenshot, install, first steps, example
  questions, security and privacy, links to the manual and to `docs/development.md`.
- `docs/development.md`: sections "User manual" and "Screenshots"; `CLAUDE.md` layout.
- Not in this change: the "Getting started" deck. The screenshot tool and workflow were merged ahead (PR #31).

## Capabilities

### New Capabilities
- `user-docs`: README sections, manual chapters, screenshots of the real views with placeholder data, manual build.

### Modified Capabilities
None.

## Impact

- New files, plus `README.md`, `docs/development.md`, `CLAUDE.md`, `Directory.Packages.props` (`Markdig`),
  `build/Build-Release.ps1`, `.github/workflows/release.yml`, `ci.yml` and `signing-test.yml` (paths).
- `SnowMcp.Manager.Core` (`ApprovalViewModel.Rows`) and `SnowMcp.Manager` (`ApprovalWindow.xaml`): the row fix only.
  `SnowMcp.Core`, `SnowMcp.Server`, `SnowMcp.Manager.Core` get no package.
- CI: new workflow `Screenshots` (check `Render screenshots (Windows)`, not required); existing check names unchanged.
