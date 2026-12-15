# Installation

There are two versions. Neither needs admin rights.

| Version | File | For | Updates |
|---|---|---|---|
| **Setup** | `SnowMcp-win-Setup.exe` | The normal case: installation for the signed-in user, Start menu entry | yes, if an update source is configured (see [Update and uninstall](10-update-and-uninstall.md)) |
| **Portable** | `SnowMcp-<version>-portable.zip` | PCs on which no programs may run from `%LOCALAPPDATA%`, or for trying it out | no |

Both files and this manual as `SnowMcp-Manual-<version>.pdf` are attached to every [release](https://github.com/trosinde/snow-mcp/releases/latest). With `SHA256SUMS.txt` from the same release you check that a file is unchanged:

```powershell
Get-FileHash .\SnowMcp-win-Setup.exe -Algorithm SHA256
```

The value shown must match the line for the file in `SHA256SUMS.txt`.

## Installing with the setup

1. Download `SnowMcp-win-Setup.exe` and start it with a double-click. No UAC prompt appears.
2. The setup installs for the signed-in user into `%LOCALAPPDATA%\SnowMcp\` and adds the Start menu entry “Snow MCP Manager”.
3. The Manager then starts and opens the main window on the page “Connection”. Its icon also appears in the notification area of the taskbar.
4. Continue with entering your instance (see [Connection and sign-in](04-connection-and-sign-in.md)).

After installation the files are here:

| Path | Content |
|---|---|
| `%LOCALAPPDATA%\SnowMcp\current\SnowMcp.Manager.exe` | Manager |
| `%LOCALAPPDATA%\SnowMcp\current\snow-mcp.exe` | MCP server and session service. This path stays the same after every update; the entries in the MCP clients never need to be changed. |
| `%LOCALAPPDATA%\SnowMcp\current\SnowMcp-Manual.pdf` | This manual |
| `%APPDATA%\SnowMcp\` | Your settings: instance (`settings.json`), catalog rules (`permissions.json`), update source (`update.json`, optional) |
| `%LOCALAPPDATA%\SnowMcpData\` | Edge profile of the session service, catalog cache and log. Created on the first start. |

Settings and data are outside the program folder, so updates, uninstall and a new installation keep them.

The Manager does not start by itself at sign-in. Start it from the Start menu when you want to approve orders (“Ask”); the MCP server and the session service do not need it for anything else. Starting the Manager a second time brings the running window to the front; only one instance runs per user.

## Silent installation (IT)

For distribution by IT,

```powershell
SnowMcp-win-Setup.exe --silent
```

installs without a window. The setup must run in the context of the user it installs for (not as SYSTEM), because it installs into that user's profile.

Each user then enters the instance once (or IT provides `%APPDATA%\SnowMcp\settings.json`, see [Reference](11-reference.md)). The sign-in always belongs to one person and cannot be distributed.

## Portable version

1. Extract `SnowMcp-<version>-portable.zip` into a folder of its own that you can write to, e.g. `%USERPROFILE%\Tools\SnowMcp`.
2. Start `SnowMcp.Manager.exe`.

Differences from the setup:

- No updates. The footer shows “Version <version> · Portable”. For a new version, extract the new ZIP file.
- No Start menu entry.
- The page “MCP clients” enters the actual path of `snow-mcp.exe` in the extracted folder. If you move the folder, add the clients there again.
- The manual `SnowMcp-Manual.pdf` is in the extracted folder.
- Settings and data are in `%APPDATA%\SnowMcp\` and `%LOCALAPPDATA%\SnowMcpData\`, as with the setup. Setup and portable version therefore share the same instance, rules and sign-in.

## SmartScreen

Releases are signed with the project's own certificate “Snow MCP Manager” (its public part is [`build/signing/SnowMcp.cer`](../../build/signing/SnowMcp.cer)). Windows does not know this certificate, and prereleases (e.g. `0.1.0-rc.1`) can be unsigned. If Windows shows “Windows protected your PC” on start, choose “More info” and then “Run anyway”. Only do this for files from the official release whose checksum matches `SHA256SUMS.txt`. IT can avoid the warning by trusting the certificate.

## AppLocker and WDAC

Some company policies (AppLocker, Windows Defender Application Control) block programs in `%LOCALAPPDATA%`. Then neither the Manager nor the server starts. Two ways out:

- IT allows the folder `%LOCALAPPDATA%\SnowMcp\`, preferably by the signing certificate rather than by path.
- You extract the portable version into a folder where programs are allowed.

Important for the exception: both programs must be allowed to run, `SnowMcp.Manager.exe` and `snow-mcp.exe`. The AI client starts the server and the server starts the session service; if only the Manager is allowed, the client reports that the server does not start.
