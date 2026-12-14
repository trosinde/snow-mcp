## Context

docs/planning.md ("MCP client page") decides: copy the client page of AzDO MCP 1:1, state of AzDO-mcp #7
("Unified client page: Copilot CLI, OpenCode 2.x and WSL", merge commit `a91f09b`, merged 2026-12-12), code and spec
only renamed. `a91f09b` is still the head of AzDO-mcp `main`; no later commit touches the copied files.

Sources (AzDO-mcp at `a91f09b`):

| AzDO MCP | Snow MCP |
|---|---|
| `openspec/specs/client-setup/spec.md` | `client-setup` (this change) |
| `openspec/specs/manager-ui/spec.md`: "MCP-Clients page", "CLI and Desktop toggle", "Content of a side" | `client-setup` requirements "MCP clients page", "CLI and Desktop toggle", "Content of a side" |
| `src/AzdoMcp.Manager.Core/Clients/ClientSetup.cs`, `JsoncEditor.cs` | `src/SnowMcp.Manager.Core/Clients/` |
| `src/AzdoMcp.Manager.Core/ViewModels/ClientsViewModel.cs` | `src/SnowMcp.Manager.Core/ViewModels/ClientsViewModel.cs` |
| `src/AzdoMcp.Manager/Views/ClientsView.xaml(.cs)` | `src/SnowMcp.Manager/Views/ClientsView.xaml(.cs)` |
| `tests/AzdoMcp.Tests/ClientPromptTests.cs`, `ClientSetupFamilyTests.cs`, class `ClientConfigWriterTests` in `ManagerTests.cs` | `tests/SnowMcp.Tests/ClientPromptTests.cs`, `ClientSetupFamilyTests.cs`, `ClientConfigWriterTests.cs` |

Snow MCP's Manager today has only the page "Catalog & permissions"; it has no `ManagerContext`, no dialog service,
no `Pill`/`StatusLevel` and fewer theme keys than AzDO MCP. Packaging (Velopack) is not built yet.

## Goals / Non-Goals

**Goals:** the AzDO page with the same behaviour, strings and tests, renamed to Snow MCP; prompts and entries free of
instance URL and session data.

**Non-Goals:** "Remove entry"; an Overview page with a client list (AzDO's Overview is not part of Snow MCP);
writing into WSL; packaging and the installed folder itself (release change).

## Decisions

### D1 Renames
`azure-devops` → `servicenow`; `azdo-mcp(.exe)` → `snow-mcp(.exe)` (`ProductInfo.ServerExe`); `AzdoMcp` folder →
`SnowMcp` (installed: `%LOCALAPPDATA%\SnowMcp\current\snow-mcp.exe`); backup suffix `.azdo-mcp-backup-` →
`.snow-mcp-backup-`, temp suffix `.azdo-mcp-tmp` → `.snow-mcp-tmp`; detection substring `azdo-mcp` → `snow-mcp`;
"AzDO MCP Manager" → "Snow MCP Manager"; namespaces `AzdoMcp.*` → `SnowMcp.*`. Placeholders in tests:
`max.muster`, `https://snow.example.local`.

### D2 Code layout
Copied as files: `Clients/ClientSetup.cs` (`ClientKind`, `OpenCodeFormat`, `ClientState`, `WriteResult`,
`ClientSetupService`), `Clients/JsoncEditor.cs` (with `ClientConfigException`), `ViewModels/ClientsViewModel.cs`
(`ClientAction`, `ClientCard`, `ToolCard`, `ClientsViewModel`), `Views/ClientsView.xaml(.cs)`. Copied in parts, since
Snow MCP lacks them:
- `Clients/ManagerEnvironment.cs`: `LocalAppData`, `AppData`, `UserProfile`, `AppDirectory`, `InstalledDirectory`,
  `IsInstalled`, `ServerExePath`, `ServerExeDisplayPath` from AzDO's `Services.cs` (no `Version`, no `ManagerExePath`).
- `Services/IDialogs.cs` with only `Info`, `Error`, `PickFolder`, `CopyText` (AzDO has more members; the others belong
  to pages Snow MCP does not have). WPF implementation `Platform/WpfDialogs.cs` (MessageBox, `OpenFolderDialog`,
  `Clipboard.SetText`).
- `ViewModels/Pill.cs`: `Pill` record and `StatusLevel` enum as in AzDO's `ManagerContext.cs`.
- Theme keys used by `ClientsView.xaml` and missing in `Themes/Theme.xaml` (`H2`, `Hint`, `Mono`, `MonoFont`,
  `RowBorder`, `SubRowBg`, `WarnBg`, `LevelDot` with `OkDot`/`WarnDot`/`ErrDot`), values from AzDO's theme except
  accent colours, which stay Snow MCP's.
Implemented with the Manager groundwork (PR #25) instead: `Platform/IDialogs.cs` (`ShowError` instead of `Error`,
CA1716), `Platform/Pill.cs`, `Platform/WpfDialogs.cs` and the pill colours. If a sibling change (Connection, Log) merges first with an equivalent dialog interface, `Pill` or theme key, the
implementation reuses it instead of adding a second one.

### D3 Constructor instead of ManagerContext
AzDO's `ClientsViewModel(ManagerContext ctx)` uses `ctx.Clients`, `ctx.Dialogs`, `ctx.Environment` and
`ctx.Connections` (short name). Snow MCP has no `ManagerContext`, so the constructor becomes
`ClientsViewModel(ClientSetupService setup, IDialogs dialogs)`; `ManagerEnvironment` comes through `setup`. Behaviour is
unchanged; tests build the view model with a temp-folder environment and a fake dialog (`FakeDialogs` records clipboard
and dialog titles, as AzDO's `ManagerHarness`).

### D4 Navigation
`MainViewModel` gets the clients page and `NavItem("clients", "MCP clients", …)` after the existing entries;
`Page` follows `Current` (today it always returns the catalog page). `MainWindow.xaml` gets a `DataTemplate` for
`ClientsViewModel`. The page is built once; `Refresh()` runs when the entry is selected so the status follows files
changed outside the Manager. Order rule in `manager-shell`: Connection, Catalog & permissions, Log, MCP clients;
entries of pages not yet built are left out, so this change and the Connection/Log changes merge in any order.

### D5 Non-rename differences (each with its reason)
1. **Test question** fixed to “Do I have pending approvals in ServiceNow?”, without AzDO's second variant “Show the
   open bugs in <short name>”. Reason: decided in docs/planning.md (2026-12-13); Snow MCP has no projects or short
   names. `TestQuestion()` has no parameter.
2. **Prompt content rules** name instance URL, cookies and tokens instead of PAT, collection URL and project name; the
   Claude Code and Copilot CLI prompts end with “Do not add any tokens, cookies, headers or URLs – Snow MCP Manager
   manages the ServiceNow session.” instead of “… tokens or PATs – AzDO MCP Manager manages them.”; `FileRules` reads
   “… (no tokens, cookies, headers, URLs or other servers either) …”. Reason: CLAUDE.md session rule and planning
   ("Prompts contain no instance URL and no session data").
3. **Page intro** “… The ServiceNow session stays in the session service and Edge, never in a client configuration.”
   instead of “PATs stay in your user profile, never in a client configuration.” Reason: Snow MCP has no PAT.
4. **Workspace folder restricted** to folders inside `%USERPROFILE%` (else "Not added" with “The workspace folder must
   be inside your user profile. Copy the entry instead.”). Reason: CLAUDE.md hard rule "Never write outside the user
   profile"; AzDO writes into any picked folder. Open question for the owner (see below).
5. **Page requirements moved** from AzDO's `manager-ui` into `client-setup` ("MCP clients page", "CLI and Desktop
   toggle", "Content of a side"). Reason: Snow MCP has no `manager-ui` capability; `manager-shell` only holds the
   window frame.
6. **Long requirements split** for the 500-character limit of `openspec validate --strict`: "OpenCode setup prompt"
   out of "Setup prompt per client"; "Invalid client file" and "Write result dialogs" made explicit from AzDO's
   "Backup before writing" scenario and code. Same behaviour.
7. **ViewModel wiring** (D3) and partial copies of `ManagerEnvironment`, dialogs and `Pill` (D2). Reason: Snow MCP's
   Manager has no `ManagerContext`; no behaviour change.
8. **No Overview client list** ("active"/"not set up"). Reason: Snow MCP has no Overview page.

### D6 No new packages
The copied code uses only `System.Text.Json`, `System.Diagnostics.Process` and WPF, all part of .NET 10.
`Directory.Packages.props` stays unchanged (AzDO's extra packages `ProtectedData`, `Velopack`, `Markdig`,
`CodeCoverage` are not used by the copied files).

## Risks / Trade-offs

- Installed path assumed as Velopack places it (`%LOCALAPPDATA%\SnowMcp\current`) → the release change must keep
  this folder; until packaging exists the page shows the portable path and note. Test
  `ClientConfigWriterTests.Installed_path_is_stable_path` pins the expectation.
- Test question needs the Approvals setting not Blocked → with Approvals Blocked the assistant answers that the tool
  is unavailable, which still proves the server is connected.
- Shared files with the Connection and Log changes (`MainViewModel`, `MainWindow.xaml`, `App.xaml.cs`,
  `Theme.xaml`, `SmokeTests`, `manager-shell` "Main window", docs) → whichever merges second rebases; the order rule
  in D4 keeps the delta texts compatible.
- Manual runs of the Manager write into the real client files of the developer → same as AzDO; backup protects them.

## Open Questions

- Workspace folder outside the user profile (D5.4): decided by the owner on 2026-12-14 – keep the restriction
  (recorded in docs/planning.md, "MCP client page").
