## MODIFIED Requirements

### Requirement: Updates
The installed Manager SHALL read the update source from `%APPDATA%\SnowMcp\update.json`; without the file, or without
`source` in it, the source SHALL be the GitHub releases of `trosinde/snow-mcp`, and `"source": ""` SHALL turn updates
off. It SHALL check at start and every six hours while it runs when `checkOnStart` is not false, and show the footer
status "Updates: up to date", "Update available (<version>)", "Updates: not configured" or "Updates: error". A
prerelease installation (version with `-`) SHALL also consider prereleases; a regular installation SHALL NOT. An update
SHALL be applied only after the user confirms "Update now"; running `snow-mcp.exe` processes and their Edge are stopped
and the Manager restarts minimized in the tray.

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

#### Scenario: Release while the Manager runs
- **WHEN** the Manager has been running for a day and a newer release appears
- **THEN** within six hours the footer shows "Update available (<version>)", and nothing is installed until the user confirms

#### Scenario: Release candidate follows release candidates
- **WHEN** 0.2.0-rc.1 is installed and 0.2.0-rc.2 is released
- **THEN** 0.2.0-rc.2 is offered; with 0.1.1 installed it is not
