# Proposal

## Why

All MCP servers of the family (AzDO, SonarQube, Dependency-Track, Polarion, ServiceNow, Outlook, Intranet) shall find,
offer and install updates the same way; Polarion MCP sets the form. Here the Manager has no built-in update source: without a hand-made `update.json` it shows "Updates: not configured" and never updates. It also checks only at start, never offers prereleases to a prerelease installation and restarts with the main window instead of in the tray.

## What changes

- GitHub releases of `trosinde/snow-mcp` are the default feed; `update.json` can still name another source or turn updates off with `"source": ""`.
- The installed Manager checks again every six hours while it runs (silently, result in the footer).
- A prerelease installation also follows prereleases (`UpdateSettings.IncludePrereleases`).
- After the update the Manager restarts minimized in the tray (`--minimized`).
- Manual chapters *Update and uninstall* and *Reference* describe this.

## Impact

- `src/SnowMcp.Manager.Core/Updates/UpdateService.cs`, `src/SnowMcp.Manager/Updater.cs`, `docs/manual/10-update-and-uninstall.md`, `docs/manual/11-reference.md`, `docs/manual/03-installation.md`, tests `UpdateServiceTests`.
- Spec `packaging`: requirement "Updates".
