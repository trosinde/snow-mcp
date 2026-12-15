# Update and uninstall

## Update

The installed version (`SnowMcp-win-Setup.exe`) keeps itself up to date: at start and every six hours while it runs, the Manager checks the GitHub releases of the project. The footer shows the result; a click on “Update available” asks before anything is installed. Running `snow-mcp.exe` processes and their Edge are stopped, the update is installed and the Manager restarts in the tray; your MCP clients start the server again on their next call. A prerelease installation (for example 0.2.0-rc.1) also gets newer prereleases, a regular one only regular releases. The portable version has no updates.

### Use another update source

Without further setting the source is GitHub releases of the project. You (or your IT) can name another source, or turn updates off with `"source": ""`, in a small file next to your settings.

Create the file `%APPDATA%\SnowMcp\update.json`:

```json
{ "source": "github:trosinde/snow-mcp" }
```

`source` can be:

| Kind | Example |
|---|---|
| GitHub releases of the repository | `github:trosinde/snow-mcp` |
| Web address of a release folder | `https://software.example.local/snow-mcp/` |
| Network or local folder | `\\fileserver\software\SnowMcp` or `C:\Updates\SnowMcp` |

A folder or web address must contain the update files of every release (`RELEASES`, `releases.win.json`, `assets.win.json` and the `.nupkg` packages).

Optionally, `"checkOnStart": false` turns off the automatic checks (at start and every six hours):

```json
{ "source": "github:trosinde/snow-mcp", "checkOnStart": false }
```

After creating or changing `update.json`, exit the Manager (tray menu “Exit”) and start it again.

### Update status in the footer

At the bottom left, the Manager shows the version and the update status, e.g. “Version 0.1.0 · Updates: up to date”.

| Footer | Meaning |
|---|---|
| “Updates: up to date” | The source was checked; there is no newer version. |
| “Update available (<version>)” | A newer version is ready. The text is a link. |
| “Updates: not configured” | Installed version, updates turned off with `"source": ""` in `update.json`. |
| “Updates: checking …” | The check is running. |
| “Installing update …” | The update is being downloaded and installed. |
| “Updates: error” | Check or installation failed, e.g. the source is not reachable. |
| “Portable” | Portable version: no updates. |

### Install an update

The Manager checks the source at start. It only installs after you confirm:

1. Click “Update available (<version>)” in the footer.
2. Read the question “Install version <version>?” – “Running snow-mcp.exe processes are stopped; the MCP clients start them again on the next call. The Manager restarts afterwards.” – and confirm with “Update now”. Cancel keeps everything as it is.
3. The update is downloaded and installed; the Manager restarts.

If it fails, the dialog “Update failed” shows the cause. Close your AI clients and try again.

What stays the same on an update:

- The path of the server `%LOCALAPPDATA%\SnowMcp\current\snow-mcp.exe`. The MCP clients do not need to be set up again.
- Your settings and rules in `%APPDATA%\SnowMcp\` and the data in `%LOCALAPPDATA%\SnowMcpData\` (Edge profile with your sign-in, cache, log).

**Without an update source** you update by running the new `SnowMcp-win-Setup.exe`. It installs over the existing version; settings and data are kept. Close the AI clients first.

**Portable version:** exit the Manager and the AI clients, extract the new `SnowMcp-<version>-portable.zip` into the same folder and replace the old files. If the folder stays the same, the entries in the clients stay valid too.

## Uninstall

### Installed version

1. Close the AI clients and exit the Manager (tray menu “Exit”). The session service ends by itself 30 seconds later and closes its Edge.
2. “Settings” → “Apps” → “Installed apps” → “Snow MCP Manager” → “Uninstall”.

Uninstalling needs no admin rights. It removes the program folder `%LOCALAPPDATA%\SnowMcp\` with Manager, server and this manual, the Start menu entry and “Start with Windows”.

**Kept** are your settings and rules in `%APPDATA%\SnowMcp\` and the data in `%LOCALAPPDATA%\SnowMcpData\` (Edge profile with the stored sign-in, catalog cache, log). A later installation finds everything again.

**Also kept** are the `servicenow` entries in the configuration files of your AI clients. After uninstalling they point to a file that no longer exists; the clients then report that the server does not start. Remove the entries in the client, e.g. for Claude Code with `claude mcp remove --scope user servicenow`, for the other clients in their file ([MCP clients](06-mcp-clients.md)). You can delete the backups `*.snow-mcp-backup-*` next to these files.

### Portable version

1. Exit the Manager (tray menu “Exit”) and close the AI clients.
2. Delete the folder of the portable version.
3. Remove the entries in the AI clients (as above).

### Remove all data

To remove the stored sign-in, the cache, the log, your settings and rules too, first use “Sign out & forget session” on the page “Connection” (before uninstalling), or later delete these folders:

```text
%LOCALAPPDATA%\SnowMcpData\
%APPDATA%\SnowMcp\
```

Requests you placed stay in ServiceNow; they belong to your account there.
