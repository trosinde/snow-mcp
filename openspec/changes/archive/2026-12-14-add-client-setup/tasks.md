# Tasks

Source state: AzDO-mcp `a91f09b` (PR #7). Test names are AzDO's, renamed only where noted.

## 1. Core copy (SnowMcp.Manager.Core)

- [x] 1.1 `Clients/JsoncEditor.cs` copied, namespace renamed (already on the base branch from the Manager groundwork, PR #25) – verify: `ClientConfigWriterTests.Opencode_jsonc_comments_are_kept`, `ClientConfigWriterTests.Empty_file_gets_entry`, `ClientConfigWriterTests.Invalid_file_is_not_written`
- [x] 1.2 `Clients/ManagerEnvironment.cs` (D2) with `%LOCALAPPDATA%\SnowMcp\current\snow-mcp.exe` – verify: `ClientConfigWriterTests.Installed_path_is_stable_path`
- [x] 1.3 `Clients/ClientSetup.cs` copied with D1 renames: entries, detection, backup `.snow-mcp-backup-<yyyyMMddHHmmss>`, temp file, CLI lookup, `RunClaudeCodeAsync` – verify: `ClientConfigWriterTests.Claude_desktop_keeps_other_servers_and_backs_up`, `ClientConfigWriterTests.Writing_twice_replaces_entry`, `ClientConfigWriterTests.Vscode_user_and_workspace`, `ClientConfigWriterTests.Claude_code_command_and_cli_detection`, `ClientConfigWriterTests.Claude_code_detected_from_user_config`, `ClientSetupFamilyTests.Copilot_cli_entry_is_written_and_detected`, `ClientSetupFamilyTests.Copilot_cli_command_and_cli_detection`, `ClientSetupFamilyTests.Opencode_new_file_gets_format_1x`, `ClientSetupFamilyTests.Opencode_2x_file_gets_entry_under_servers_and_keeps_others`, `ClientSetupFamilyTests.Wsl_path_conversion`, `ClientSetupFamilyTests.Wsl_entry_uses_mnt_path`
- [x] 1.4 Prompts, prompt targets and `TestQuestion()` with D5.1 and D5.2 – verify: `ClientPromptTests.Claude_code_prompt_runs_add_and_checks_list`, `ClientPromptTests.Opencode_prompt_checks_version_and_keeps_both_formats`, `ClientPromptTests.Opencode_wsl_prompt_uses_mnt_path`, `ClientPromptTests.Copilot_cli_prompt_runs_add_and_checks_list`, `ClientPromptTests.Desktop_prompt_is_for_an_assistant_with_file_access`, `ClientPromptTests.Vscode_prompt_uses_user_mcp_json`, `ClientPromptTests.Every_client_has_a_prompt`, `ClientPromptTests.Test_question_is_pending_approvals` (renamed from `Test_question_with_and_without_projects`)
- [x] 1.5 No instance URL or session data in entries and prompts: settings file with `https://snow.example.local` in the test's temp folder – verify: `ClientConfigWriterTests.No_secret_or_url_in_client_configs`, `ClientPromptTests.Prompts_contain_no_instance_url_or_session_data` (renamed from `Prompts_contain_no_secrets_urls_or_project_names`)
- [x] 1.6 Workspace folder inside `%USERPROFILE%` only (D5.4) – verify: new `ClientConfigWriterTests.Workspace_outside_profile_is_not_written`

## 2. Page view model

- [x] 2.1 `Services/IDialogs.cs` (D2), `ViewModels/Pill.cs`, test `FakeDialogs` (clipboard, last dialog title and text) – taken from the Manager groundwork (PR #25) as `Platform/IDialogs.cs` (`Error` named `ShowError` for CA1716) and `Platform/Pill.cs`; `FakeDialogs` in `tests/SnowMcp.Tests/ClientTestSupport.cs` – verify: `dotnet build SnowMcp.slnx` without warnings
- [x] 2.2 `ViewModels/ClientsViewModel.cs` copied with D3 constructor, D5.3 intro, strings "Added"/"Not added", no "Remove entry" – verify: `ClientConfigWriterTests.Clients_page_copy_command_and_status`, `ClientSetupFamilyTests.Page_has_three_tools_with_cli_first`, `ClientSetupFamilyTests.Page_prompt_is_folded_and_copy_works_folded`, `ClientSetupFamilyTests.Page_opencode_wsl_switch`, `ClientSetupFamilyTests.Page_opencode_desktop_has_no_prompt_and_mirrors_status`, `ClientPromptTests.Copy_prompt_puts_it_on_the_clipboard`, `ClientPromptTests.Opencode_servers_block_is_valid_and_duplicate_is_flagged`, new `ClientSetupFamilyTests.Write_shows_added_with_backup_and_not_added_on_invalid_file`, new `ClientSetupFamilyTests.No_side_offers_remove_entry`

## 3. WPF and navigation

- [x] 3.1 `Views/ClientsView.xaml(.cs)` copied (status pill template kept in the view); missing theme keys added to `Themes/Theme.xaml` (D2); `Platform/WpfDialogs.cs` from the groundwork (PR #25) – verify: build on Windows CI; manual check on Windows: three cards, CLI | Desktop toggle, Windows | WSL, "Show prompt"/"Hide prompt", "Copy prompt" (moved to the final manual test in `docs/planning.md`)
- [x] 3.2 `MainViewModel`: nav entry "MCP clients" last, `Page` follows `Current`, refresh on selection (D4; through `IActivatablePage.Activate` since the Log page); `MainWindow.xaml` data template; `App.xaml.cs` builds `ClientSetupService(ManagerEnvironment.FromSystem())` and `WpfDialogs` – verify: `SmokeTests.Main_window_title_navigation_and_tray_menu` updated to the entries `Catalog & permissions`, `MCP clients` (plus Connection and Log if already merged, in design order), new `SmokeTests.Selecting_mcp_clients_shows_the_page`
- [x] 3.3 Manual check on Windows with a test profile: "Write to config" for Claude Desktop, Copilot CLI, VS Code user file and OpenCode creates the backup, shows "Added", status "set up"; client restart and the test question “Do I have pending approvals in ServiceNow?” answered – verify: owner at the final manual test (moved to the final manual test in `docs/planning.md`)

## 4. Docs and checks

- [x] 4.1 `docs/development.md`: Manager pages (MCP clients), client files written, backup naming; CLAUDE.md layout row of `SnowMcp.Manager` names the page; `docs/planning.md` status (client page done) and final-test list (one client per tool, test question) – verify: owner reads them at the final manual test (listed in the final manual test in `docs/planning.md`)
- [x] 4.2 Full run – verify: `dotnet test --solution SnowMcp.slnx`, `openspec validate --all --strict`, CI green on Windows and Linux, `git diff main -- Directory.Packages.props` empty, `grep -rn "azure-devops\|azdo-mcp" src tests` empty

## Workflow follow-up

- After merge: `openspec archive add-client-setup`.
