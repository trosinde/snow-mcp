# client-setup Specification

## Purpose
Lets the user register snow-mcp.exe in supported MCP clients with one click or a setup prompt, without putting any
instance URL or ServiceNow session value into a client configuration or prompt.

## Requirements

### Requirement: Supported clients
The Manager SHALL support three tools, each with a command-line and a desktop variant: Claude (Claude Code, Claude
Desktop), GitHub Copilot (Copilot CLI, VS Code) and OpenCode (OpenCode, OpenCode Desktop). For Claude Code, Claude
Desktop, Copilot CLI, VS Code and OpenCode it SHALL detect whether a `servicenow` entry pointing to `snow-mcp` exists
and show "set up" or "not set up".

#### Scenario: Detect existing entry
- **WHEN** `claude_desktop_config.json` contains a server entry `servicenow` pointing to `snow-mcp.exe`
- **THEN** Claude Desktop shows "set up"

#### Scenario: Copilot CLI detected
- **WHEN** `%USERPROFILE%\.copilot\mcp-config.json` contains `mcpServers` → `servicenow` pointing to `snow-mcp.exe`
- **THEN** Copilot CLI shows "set up"

#### Scenario: No entry
- **WHEN** the client file does not exist
- **THEN** the side shows "not set up"

### Requirement: Server entry content
Every written entry SHALL use the server name `servicenow`, the command `snow-mcp.exe` in the program folder (installed:
`%LOCALAPPDATA%\SnowMcp\current\snow-mcp.exe`, expanded; portable: the folder of the running Manager) and the argument
`--stdio`, and SHALL contain no instance URL, no session value (cookie, token) and no environment variable.

#### Scenario: Installed path
- **WHEN** the Manager runs from `%LOCALAPPDATA%\SnowMcp\current`
- **THEN** every entry uses `%LOCALAPPDATA%\SnowMcp\current\snow-mcp.exe` (expanded) with `--stdio`

#### Scenario: No secrets in client config
- **WHEN** the settings hold the instance `https://snow.example.local` and an entry is written for any client
- **THEN** the client file contains neither `snow.example.local` nor a cookie or token

### Requirement: Claude Code
For Claude Code the Manager SHALL offer "Copy command" (`claude mcp add --scope user servicenow -- "<exe>" --stdio`)
and "Run", which runs the command if the `claude` CLI is found on PATH.

#### Scenario: CLI missing
- **WHEN** "Run" is clicked and `claude` is not on PATH
- **THEN** the Manager shows “Claude Code CLI (“claude”) not found. Copy the command and run it in a terminal.” and the command stays copyable

#### Scenario: Copy command
- **WHEN** "Copy command" is clicked on the Claude Code side
- **THEN** the clipboard holds `claude mcp add --scope user servicenow -- "<exe>" --stdio`

### Requirement: File-based clients
For Claude Desktop (`%APPDATA%\Claude\claude_desktop_config.json`), Copilot CLI (`%USERPROFILE%\.copilot\mcp-config.json`),
OpenCode (`%USERPROFILE%\.config\opencode\opencode.jsonc` or `opencode.json`) and VS Code (user
`%APPDATA%\Code\User\mcp.json` or workspace `.vscode\mcp.json`) the Manager SHALL add or update only its own entry and
keep all other content.

#### Scenario: Keep other servers
- **WHEN** the Claude Desktop config already lists other MCP servers
- **THEN** after writing they are unchanged and `servicenow` is added

#### Scenario: JSONC comments kept
- **WHEN** `opencode.jsonc` contains comments
- **THEN** the comments are still present after writing

#### Scenario: Writing twice
- **WHEN** the entry is written twice
- **THEN** the file holds exactly one `servicenow` entry

### Requirement: Workspace folder inside the user profile
"Workspace .vscode/mcp.json …" SHALL write only when the chosen folder lies inside `%USERPROFILE%`. Otherwise it SHALL
write nothing and show "Not added" with “The workspace folder must be inside your user profile. Copy the entry
instead.”

#### Scenario: Folder outside the profile
- **WHEN** the user picks `D:\work\demo` as workspace folder
- **THEN** no file is written and "Not added" shows the message

#### Scenario: Folder inside the profile
- **WHEN** the user picks a folder under `%USERPROFILE%`
- **THEN** `.vscode\mcp.json` in it gets the `servicenow` entry under `servers`

### Requirement: Backup before writing
Before changing a client file the Manager SHALL save a copy next to it named `<file>.snow-mcp-backup-<yyyyMMddHHmmss>`
(local time) and SHALL replace the file through a temporary file `<file>.snow-mcp-tmp`.

#### Scenario: Backup created
- **WHEN** an entry is written to an existing file
- **THEN** a backup with the original content exists and the dialog "Added" names it

#### Scenario: New file without backup
- **WHEN** the client file does not exist yet
- **THEN** it is created with the entry and no backup is made

### Requirement: Invalid client file
When a client file is not valid JSON or JSONC, the Manager SHALL not write it, SHALL show "Not added" with
“The file was not changed.” and the parse error, and the side SHALL show "File faulty" (red).

#### Scenario: Invalid client file
- **WHEN** the client file is not valid JSON
- **THEN** the Manager does not write, reports the parse error and the side shows "File faulty"

### Requirement: Write result dialogs
After a successful write the Manager SHALL show the dialog "Added" with the file path, the backup file name if one was
made and “Restart the client so it loads the server.”; on failure the dialog "Not added". There SHALL be no action to
remove an entry.

#### Scenario: Added
- **WHEN** "Write to config" succeeds on the Claude Desktop side
- **THEN** the dialog "Added" names the file and asks to restart the client, and the side shows "set up"

#### Scenario: No remove action
- **WHEN** any side is shown
- **THEN** it offers no "Remove entry" action

### Requirement: Setup prompt per client
For Claude Code, Claude Desktop, Copilot CLI, VS Code and OpenCode (Windows and WSL) the Manager SHALL provide an English
setup prompt to paste into an AI assistant. It SHALL name the server name `servicenow`, the program path, the client's
config location and the exact entry, and SHALL tell the assistant to back up the file first, keep all other content
and write valid JSON.

#### Scenario: Claude Code prompt
- **WHEN** the Claude Code prompt is shown
- **THEN** it asks to run `claude mcp add --scope user servicenow -- "<exe>" --stdio` and to check the result with `claude mcp list`

#### Scenario: Copilot CLI prompt
- **WHEN** the Copilot CLI prompt is shown
- **THEN** it asks to run `copilot mcp add servicenow -- "<exe>" --stdio`, to replace an existing entry in `~/.copilot/mcp-config.json` and to check the result with `copilot mcp list`

#### Scenario: VS Code prompt
- **WHEN** the VS Code prompt is shown
- **THEN** it names the user `mcp.json`, the `servers` entry with `"type":"stdio"` and asks to start “servicenow” from “MCP: List Servers”

#### Scenario: Claude Desktop prompt for an assistant with file access
- **WHEN** the Claude Desktop prompt is shown
- **THEN** it is marked "for an assistant with file access (e.g. Claude Code)" and names `claude_desktop_config.json` with the `mcpServers` entry

### Requirement: OpenCode setup prompt
The OpenCode prompt SHALL ask to run `opencode --version` first, name the entry
`"servicenow": {"type":"local","command":["<exe>","--stdio"],"enabled":true}`, put it directly under “mcp” for
OpenCode 1.x and under “mcp” → “servers” for 2.x, and tell the assistant not to move other servers between the two
levels.

#### Scenario: OpenCode prompt checks the version
- **WHEN** the OpenCode prompt is shown
- **THEN** it contains `opencode --version`, the entry and both levels “mcp” and “mcp” → “servers”

#### Scenario: OpenCode prompt fixes no wrapper
- **WHEN** the OpenCode prompt is shown
- **THEN** it does not ask to move entries out of a `servers` key under `mcp`, because that key is the format of OpenCode 2.x

### Requirement: Prompt content rules
A setup prompt SHALL contain no instance URL, no session value (cookie, token) and no other ServiceNow data from the
settings, and SHALL tell the assistant not to add or change tokens, cookies, headers or URLs.

#### Scenario: No instance or session data in prompts
- **WHEN** the settings hold the instance `https://snow.example.local`
- **THEN** no prompt (including the WSL prompt) contains `snow.example.local`, and every prompt contains the word “tokens”

### Requirement: Test question
Each side with a setup prompt SHALL show the test question for after the client restart:
“Test question after the restart: “Do I have pending approvals in ServiceNow?””.

#### Scenario: Test question shown
- **WHEN** the Claude Code side is shown
- **THEN** its test question reads “Test question after the restart: “Do I have pending approvals in ServiceNow?””

### Requirement: GitHub Copilot CLI
For Copilot CLI the Manager SHALL offer "Write to config", which writes
`{"type":"local","command":"<exe>","args":["--stdio"],"tools":["*"]}` under `mcpServers` → `servicenow` in
`%USERPROFILE%\.copilot\mcp-config.json`, and "Copy command" (`copilot mcp add servicenow -- "<exe>" --stdio`).
When `copilot` is not on PATH the side SHALL say so; writing the file SHALL still work.

#### Scenario: Write without the CLI
- **WHEN** `copilot` is not on PATH and "Write to config" is clicked
- **THEN** the entry is written and the hint “Copilot CLI (“copilot”) not found on PATH – copy the command or write the file.” is shown

### Requirement: OpenCode configuration format
The Manager SHALL detect the OpenCode format from the existing file (2.x when `mcp` holds an object `servers`,
otherwise 1.x), write the entry on that level (1.x: `mcp` → `servicenow`, 2.x: `mcp` → `servers` → `servicenow`), never
move other servers, and show "set up · format 1.x" or "set up · format 2.x".

#### Scenario: 2.x file
- **WHEN** `opencode.json` contains `"mcp": { "servers": { "other": { … } } }` and the entry is written
- **THEN** `servicenow` is added under `mcp` → `servers`, `other` is unchanged and the status is "set up · format 2.x"

#### Scenario: New file
- **WHEN** no OpenCode file exists and the entry is written
- **THEN** `opencode.jsonc` is created with `servicenow` directly under `mcp` and the status is "set up · format 1.x"

### Requirement: OpenCode entry on both levels
When the `servicenow` entry exists both under `mcp` and under `mcp` → `servers`, the OpenCode side SHALL show "check"
(yellow) with the hint ““servicenow” is under “mcp” and under “mcp” → “servers” – keep one”.

#### Scenario: Entry on both levels
- **WHEN** `servicenow` is under `mcp` and under `mcp` → `servers`
- **THEN** the OpenCode side shows "check" and the hint

### Requirement: OpenCode in WSL
The OpenCode side SHALL offer a switch "Windows | WSL". For WSL it SHALL show the entry with the program path as
`/mnt/<drive>/…`, the location `~/.config/opencode/opencode.json (in WSL) · the Manager cannot write into WSL`, the
status "copy to set up", only the action "Copy JSON", and a WSL setup prompt; the Manager SHALL NOT write into WSL.

#### Scenario: WSL path
- **WHEN** the program path is `C:\Users\max.muster\AppData\Local\SnowMcp\current\snow-mcp.exe` and WSL is chosen
- **THEN** the entry uses `/mnt/c/Users/max.muster/AppData/Local/SnowMcp/current/snow-mcp.exe`

### Requirement: OpenCode Desktop
The OpenCode Desktop side SHALL show no entry and no prompt, but the text “No config of its own: uses the configuration
of the OpenCode server it connects to (Windows or WSL).”, the action "Copy config path" and the status "uses OpenCode
config", green when the OpenCode side is set up.

#### Scenario: Desktop mirrors the CLI status
- **WHEN** OpenCode is set up
- **THEN** OpenCode Desktop shows "uses OpenCode config" in green

### Requirement: MCP clients page
The page SHALL show the heading "Connect MCP clients", the note that each client starts `snow-mcp.exe --stdio` itself
and that the ServiceNow session never goes into a client configuration, the program path with "Copy path" and the note
that it stays the same after updates, and one card per tool: Claude, GitHub Copilot, OpenCode.

#### Scenario: Path shown
- **WHEN** the Manager runs from the installed location
- **THEN** the path `%LOCALAPPDATA%\SnowMcp\current\snow-mcp.exe` is shown with "Copy path" and the note “The path stays the same after updates. Every change makes a backup of the client file first.”

#### Scenario: Portable path
- **WHEN** the Manager runs from another folder
- **THEN** that folder's `snow-mcp.exe` is shown with “Portable: the path changes when the folder is moved – then add the server again. Every change makes a backup of the client file first.”

### Requirement: CLI and Desktop toggle
Each tool card SHALL have a toggle between its command-line and desktop side ("Claude Code | Claude Desktop", "Copilot
CLI | VS Code", "OpenCode | OpenCode Desktop") with a status dot on each side. It SHALL start on the command-line side
and show one side at a time.

#### Scenario: Toggle side
- **WHEN** the user clicks "Claude Desktop" on the Claude card
- **THEN** the card shows the Claude Desktop side with its status, entry and prompt

### Requirement: Content of a side
A side SHALL show its name, "CLI" or "Desktop", its status, the location, the entry, the actions, the section "Setup
prompt" with its target, "Show prompt"/"Hide prompt" and "Copy prompt", and the test question. The prompt text SHALL be
folded by default.

#### Scenario: Unfold prompt
- **WHEN** the user clicks "Show prompt"
- **THEN** the prompt text is shown and the button reads "Hide prompt"

#### Scenario: Copy prompt while folded
- **WHEN** the user clicks "Copy prompt" on the OpenCode side while the prompt is folded
- **THEN** the full OpenCode setup prompt is on the clipboard
