# packaging Specification

## Purpose
How Snow MCP Manager and snow-mcp.exe are built, signed, released, installed per user without admin rights, updated and removed.

## Requirements

### Requirement: Per-user installer without UAC
`SnowMcp-win-Setup.exe` SHALL install for the current user only into `%LOCALAPPDATA%\SnowMcp\`, SHALL NOT
trigger a UAC prompt, SHALL create a Start-menu shortcut "Snow MCP Manager" and SHALL start the Manager after
installation. Uninstall SHALL remove `%LOCALAPPDATA%\SnowMcp\` and the shortcut.
The shortcut and both executables SHALL show the Snow MCP icon (petrol square, mint snow star).

#### Scenario: Install as standard user
- **WHEN** a standard user without admin rights runs `SnowMcp-win-Setup.exe`
- **THEN** installation completes without a UAC prompt, the Start menu has "Snow MCP Manager" and the Manager runs in the tray

### Requirement: Stable executable path
After installation and after every update the server SHALL be at `%LOCALAPPDATA%\SnowMcp\current\snow-mcp.exe`,
next to `SnowMcp.Manager.exe`, so MCP client configs never need changing.

#### Scenario: Path survives update
- **WHEN** version 0.1.1 is applied over 0.1.0
- **THEN** `%LOCALAPPDATA%\SnowMcp\current\snow-mcp.exe` exists and its file version is 0.1.1

### Requirement: Self-contained
`SnowMcp.Manager.exe` and `snow-mcp.exe` SHALL be self-contained win-x64 builds that need no installed .NET
runtime.

#### Scenario: Clean machine
- **WHEN** the setup runs on Windows without any .NET runtime
- **THEN** the Manager starts and `snow-mcp.exe check` runs

### Requirement: Portable package
`SnowMcp-<Version>-portable.zip` SHALL contain `SnowMcp.Manager.exe` and `snow-mcp.exe` without Velopack's
`Update.exe` and SHALL run after unpacking to any user-writable folder without installation. In portable mode
the Manager SHALL NOT check for or offer updates and its footer SHALL show "Portable".

#### Scenario: Run from Downloads
- **WHEN** the zip is unpacked to `%USERPROFILE%\Downloads\SnowMcp` and `SnowMcp.Manager.exe` is started
- **THEN** it runs, no update check is made and the footer shows "Version <version> · Portable"

### Requirement: User data separate from program
Data (`%LOCALAPPDATA%\SnowMcpData\`: Edge profile, cache, logs) and settings (`%APPDATA%\SnowMcp\`) SHALL live
outside the program folder, so updates, uninstall and reinstall keep them. Nothing SHALL be written outside the
user profile.

#### Scenario: Reinstall keeps settings
- **WHEN** the user uninstalls and installs again
- **THEN** the instance URL and the permission rules are still present

### Requirement: Updates
The installed Manager SHALL take the update source from `%APPDATA%\SnowMcp\update.json`, by default the GitHub
releases of `trosinde/snow-mcp` (`"source": ""` turns updates off), and show the update state in the footer. An update
SHALL be applied only after the user confirms "Update now"; running `snow-mcp.exe` processes and their Edge are
stopped and the Manager restarts minimized in the tray.

#### Scenario: Update available
- **WHEN** the source has a newer release
- **THEN** the footer shows "Update available (<version>)" as a link, and clicking it asks with the button "Update now"

#### Scenario: Cancel
- **WHEN** the user cancels the question
- **THEN** nothing is downloaded and the footer still shows "Update available (<version>)"

#### Scenario: No setup needed
- **WHEN** `update.json` is missing
- **THEN** the Manager checks the GitHub releases of `trosinde/snow-mcp`

#### Scenario: No source
- **WHEN** `update.json` contains `"source": ""`
- **THEN** the footer shows "Updates: not configured"

### Requirement: Update schedule and channel
The installed Manager SHALL check silently at start and every six hours while it runs, unless the update settings turn
the check off. A prerelease installation (version with `-`) SHALL also consider prereleases; a regular installation
SHALL NOT.

#### Scenario: Release while the Manager runs
- **WHEN** the Manager has been running for a day and a newer release appears
- **THEN** within six hours the footer shows "Update available (<version>)", and nothing is installed until the user confirms

#### Scenario: Release candidate follows release candidates
- **WHEN** 0.2.0-rc.1 is installed and 0.2.0-rc.2 is released
- **THEN** 0.2.0-rc.2 is offered; with 0.1.1 installed it is not

### Requirement: Build script
`build/Build-Release.ps1 -Version <x.y.z>` SHALL restore, build, run the tests, publish both executables, sign
them when a certificate is given, and produce in `artifacts/release` `SnowMcp-win-Setup.exe`,
`SnowMcp-<x.y.z>-portable.zip`, the Velopack update files and `SHA256SUMS.txt`, failing with a non-zero exit
code if any step fails.

#### Scenario: Failing test stops build
- **WHEN** a unit test fails
- **THEN** the script stops before packaging and exits non-zero

### Requirement: Signed release
With a certificate the script SHALL verify after packaging that the setup and every executable in the full
package and in the portable zip carry a valid signature, and that `snow-mcp.exe` and `SnowMcp.*.exe` are signed
by the release certificate. A regular release without certificate SHALL fail; a prerelease MAY be unsigned.

#### Scenario: Signed build passes verification
- **WHEN** the script runs with a trusted code signing certificate
- **THEN** `build/Test-ReleaseSignatures.ps1` reports every executable as verified

#### Scenario: Tampered executable stops build
- **WHEN** `snow-mcp.exe` in the portable zip is patched, unsigned or signed by another certificate
- **THEN** the verification fails and names `snow-mcp.exe`

### Requirement: Release workflow
Pushing a tag `v<x.y.z>` or running the workflow `Release` with an existing tag SHALL build with the repository
secrets `SIGNING_PFX_BASE64` and `SIGNING_PFX_PASSWORD`, scan the release SBOM with Grype (fail on high or
critical) and create a GitHub release with the setup, portable zip, Velopack files, SBOM and `SHA256SUMS.txt`.

#### Scenario: Missing asset stops release
- **WHEN** the build output has no `SnowMcp-win-Setup.exe`
- **THEN** the workflow fails before a release is created
