## Why

The user has to register `snow-mcp.exe` by hand in Claude, GitHub Copilot or OpenCode today. docs/planning.md
("MCP client page") decides to copy the client page of AzDO MCP 1:1 (state of AzDO-mcp #7, merge commit
`a91f09b`), with code and OpenSpec spec only renamed, so the family behaves the same everywhere.

## What Changes

- New Manager page "MCP clients" with three tool cards (Claude, GitHub Copilot, OpenCode), each with a
  CLI | Desktop toggle; OpenCode with Windows | WSL.
- Per side: status ("set up", "not set up", "check", "File faulty"), location, entry, actions, folded setup prompt
  with "Show prompt"/"Hide prompt" and "Copy prompt", and the test question
  "Do I have pending approvals in ServiceNow?".
- One-click writing for Claude Desktop, Copilot CLI, VS Code and OpenCode (Windows) with a comment-preserving
  JSON/JSONC editor and a timestamped backup; dialogs "Added" / "Not added"; no "Remove entry".
- "Run" / "Copy command" for Claude Code (`claude mcp add --scope user servicenow -- "<exe>" --stdio`).
- Every entry and prompt uses the server name `servicenow` and `snow-mcp.exe --stdio`; prompts and entries contain
  no instance URL, no session values (cookies, tokens) and no other ServiceNow data.
- Navigation gets the entry "MCP clients" after "Log".

## Capabilities

### New Capabilities
- `client-setup`: register Snow MCP in supported MCP clients (copy of AzDO MCP's `client-setup` plus its
  "MCP-Clients page", "CLI and Desktop toggle" and "Content of a side" requirements from `manager-ui`).

### Modified Capabilities
- `manager-shell`: requirement "Main window" names the navigation order with "MCP clients" last.

## Impact

- `SnowMcp.Manager.Core`: new `Clients/` (`ClientSetupService`, `JsoncEditor`, `ManagerEnvironment`),
  `ViewModels/ClientsViewModel.cs`, a small dialog interface and the status pill; `MainViewModel` gets the page.
  No new packages (`System.Text.Json` is part of .NET).
- `SnowMcp.Manager`: `Views/ClientsView.xaml(.cs)`, data template in `MainWindow.xaml`, WPF dialog implementation,
  theme keys used by the copied view, wiring in `App.xaml.cs`.
- Tests: `ClientPromptTests`, `ClientSetupFamilyTests`, `ClientConfigWriterTests` (renamed copies), `SmokeTests`
  navigation assertion.
- Docs: `docs/development.md` (Manager pages, client files), `docs/planning.md` status and final-test list.
- Writes only into the user's client files under `%APPDATA%` and `%USERPROFILE%`, plus a VS Code workspace folder
  the user picks inside the user profile.
