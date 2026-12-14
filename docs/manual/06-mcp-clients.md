# MCP clients

Your AI client starts the MCP server itself: it runs `snow-mcp.exe --stdio` and offers its tools to the assistant. The page “MCP clients” (heading “Connect MCP clients”) adds this server, named `servicenow`, to the configuration of your client – with one click or with a setup prompt that you paste into the assistant.

![Page MCP clients with one card each for Claude, GitHub Copilot and OpenCode](images/clients.png)

No instance address, password, cookie or token goes into a client configuration or a setup prompt. The ServiceNow session stays in the session service and its Edge.

## Program path

The card “Program” at the top shows the path of `snow-mcp.exe` that goes into every entry, with “Copy path”:

- installed: `%LOCALAPPDATA%\SnowMcp\current\snow-mcp.exe` – “The path stays the same after updates.”, so the entries never need to be changed;
- portable: the folder of the running Manager. If you move the folder, add the clients again.

## One card per tool

There is one card each for **Claude**, **GitHub Copilot** and **OpenCode**. A toggle at the top right switches between the command-line and the desktop variant (“Claude Code | Claude Desktop”, “Copilot CLI | VS Code”, “OpenCode | OpenCode Desktop”); the dot on each side shows its status. Each side shows the file and the entry, its status, the actions and a setup prompt.

| Side | File | Actions |
|---|---|---|
| Claude Code | none – registered with the `claude` command line in user scope | “Run” runs `claude mcp add --scope user servicenow -- "<exe>" --stdio` (needs `claude` on PATH); “Copy command” |
| Claude Desktop | `%APPDATA%\Claude\claude_desktop_config.json` → “mcpServers” | “Write to config” |
| Copilot CLI | `%USERPROFILE%\.copilot\mcp-config.json` → “mcpServers” | “Write to config”; “Copy command” (`copilot mcp add servicenow -- "<exe>" --stdio`) |
| VS Code | `%APPDATA%\Code\User\mcp.json` → “servers” | “User mcp.json”; “Workspace .vscode/mcp.json …” for one workspace folder inside your user profile |
| OpenCode | `%USERPROFILE%\.config\opencode\opencode.jsonc` (or `opencode.json`) | “Write to config”; “Copy JSON”; switch “Windows | WSL” |
| OpenCode Desktop | – “No config of its own: uses the configuration of the OpenCode server it connects to (Windows or WSL).” | “Copy config path” |

Status:

| Status | Meaning |
|---|---|
| “set up” | The file has a `servicenow` entry that points to `snow-mcp` (OpenCode: “set up · format 1.x” or “set up · format 2.x”) |
| “not set up” | No entry yet |
| “check” (yellow) | Something to look at, e.g. the OpenCode entry exists on two levels |
| “File faulty” (red) | The file is not valid JSON/JSONC; the Manager does not write it |
| “copy to set up” | OpenCode in WSL: the Manager cannot write into WSL; copy the entry |
| “uses OpenCode config” | OpenCode Desktop; green when the OpenCode side is set up |

If `copilot` is not on PATH, the Copilot CLI side says “Copilot CLI (“copilot”) not found on PATH – copy the command or write the file.”; writing the file still works.

## What a write does

- Only the `servicenow` entry is added or updated; comments and every other entry in the file stay.
- Before an existing file is changed, it is copied next to itself as `<file>.snow-mcp-backup-<yyyyMMddHHmmss>`.
- A file that is not valid JSON/JSONC is not changed: dialog “Not added” with “The file was not changed.” and the cause.
- After a successful write the dialog “Added” shows the file, the backup and “Restart the client so it loads the server.”

There is no “Remove entry”. To remove the server from a client, see [Update and uninstall](10-update-and-uninstall.md#uninstall).

**VS Code workspace:** “Workspace .vscode/mcp.json …” writes only into folders inside your user profile. For any other folder the Manager shows “Not added” with “The workspace folder must be inside your user profile. Copy the entry instead.”

**OpenCode 1.x and 2.x:** the Manager detects the format from your file and writes the entry on the right level (1.x: `mcp` → `servicenow`, 2.x: `mcp` → `servers` → `servicenow`). Other servers are never moved. If `servicenow` is on both levels, the side shows “check” – keep one.

**OpenCode in WSL:** switch to “WSL”. The entry uses the program path as `/mnt/c/…`; copy it into `~/.config/opencode/opencode.json` in WSL, or use the WSL setup prompt.

## Setup prompt

Every side (except OpenCode Desktop) has a folded “Setup prompt” with “Show prompt” / “Hide prompt” and “Copy prompt”. Paste it into the assistant named below it (e.g. “Paste into Claude Code”): it tells the assistant the server name, the program path, the file and the exact entry, to back up the file first, keep all other content and write valid JSON – and not to add tokens, cookies, headers or URLs.

## Test

Restart the client after adding the server. Then ask the test question shown on the page:

```text
Do I have pending approvals in ServiceNow?
```

The assistant calls `snow_list_my_approvals`. The first call may take a few seconds while the session service starts Edge and signs in. If it answers with your approvals (or that there are none), everything works. If not, see [Messages and troubleshooting](09-messages-and-troubleshooting.md).

## By hand

Any other MCP client: add a local stdio server named `servicenow` with the command `snow-mcp.exe` (full path) and the argument `--stdio`, no environment variables. For example, Claude Code:

```powershell
claude mcp add --scope user servicenow -- "$env:LOCALAPPDATA\SnowMcp\current\snow-mcp.exe" --stdio
```
