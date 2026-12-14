using System.Text.Json.Nodes;
using SnowMcp.Manager.Core.Clients;
using SnowMcp.Manager.Core.ViewModels;

namespace SnowMcp.Tests;

/// <summary>Copied from AzDO MCP's ClientSetupFamilyTests (state a91f09b), renamed to Snow MCP: Copilot CLI, OpenCode
/// 1.x/2.x and WSL, tool cards with CLI | Desktop toggle.</summary>
public sealed class ClientSetupFamilyTests : IDisposable
{
    private readonly ClientTestProfile _p = new();

    public void Dispose() => _p.Dispose();

    [Fact]
    public void Copilot_cli_entry_is_written_and_detected()
    {
        var s = _p.Clients;
        Assert.Equal(Path.Join(_p.Profile, ".copilot", "mcp-config.json"), s.CopilotCliConfig);
        Assert.False(s.Detect(ClientKind.CopilotCli).IsConfigured);

        Directory.CreateDirectory(Path.GetDirectoryName(s.CopilotCliConfig)!);
        File.WriteAllText(s.CopilotCliConfig, """{ "mcpServers": { "other": { "type": "local", "command": "other.exe" } } }""");
        var r = s.WriteCopilotCli();

        var json = JsonNode.Parse(File.ReadAllText(s.CopilotCliConfig))!;
        var entry = json["mcpServers"]!["servicenow"]!;
        Assert.Equal("local", entry["type"]!.GetValue<string>());
        Assert.Equal(s.ExePath, entry["command"]!.GetValue<string>());
        Assert.Equal("--stdio", entry["args"]![0]!.GetValue<string>());
        Assert.Equal("*", entry["tools"]![0]!.GetValue<string>());
        Assert.Equal("other.exe", json["mcpServers"]!["other"]!["command"]!.GetValue<string>());
        Assert.NotNull(r.BackupPath);
        Assert.True(s.Detect(ClientKind.CopilotCli).IsConfigured);
        Assert.DoesNotContain("http", File.ReadAllText(s.CopilotCliConfig), StringComparison.Ordinal);
    }

    [Fact]
    public void Copilot_cli_command_and_cli_detection()
    {
        var s = _p.Clients;
        Assert.Equal($"copilot mcp add servicenow -- \"{s.ExePath}\" --stdio", s.CopilotCliCommand);
        Assert.Null(ClientSetupService.FindCopilotCli(_p.Dir));
        File.WriteAllText(Path.Join(_p.Dir, "copilot.cmd"), "");
        Assert.Equal(Path.Join(_p.Dir, "copilot.cmd"), ClientSetupService.FindCopilotCli(_p.Dir));
    }

    [Fact]
    public void Opencode_new_file_gets_format_1x()
    {
        var s = _p.Clients;
        Assert.Equal(OpenCodeFormat.V1, s.DetectOpenCodeFormat());
        s.WriteOpenCode();
        var json = JsoncEditor.Parse(File.ReadAllText(s.OpenCodeConfig))!;
        Assert.NotNull(json["mcp"]!["servicenow"]);
        Assert.Null(json["mcp"]!["servers"]);
        var state = s.Detect(ClientKind.OpenCode);
        Assert.True(state.IsConfigured);
        Assert.Equal("format 1.x", state.Detail);
    }

    [Fact]
    public void Opencode_2x_file_gets_entry_under_servers_and_keeps_others()
    {
        var s = _p.Clients;
        Directory.CreateDirectory(Path.GetDirectoryName(s.OpenCodeConfig)!);
        File.WriteAllText(s.OpenCodeConfig, """
            {
              // comment stays
              "mcp": {
                "servers": {
                  "other": { "type": "local", "command": ["other"] }
                }
              }
            }
            """);
        Assert.Equal(OpenCodeFormat.V2, s.DetectOpenCodeFormat());

        s.WriteOpenCode();
        var text = File.ReadAllText(s.OpenCodeConfig);
        Assert.Contains("// comment stays", text, StringComparison.Ordinal);
        var json = JsoncEditor.Parse(text)!;
        Assert.Equal(s.ExePath, json["mcp"]!["servers"]!["servicenow"]!["command"]![0]!.GetValue<string>());
        Assert.NotNull(json["mcp"]!["servers"]!["other"]);
        Assert.Null(json["mcp"]!["servicenow"]);
        var state = s.Detect(ClientKind.OpenCode);
        Assert.True(state.IsConfigured);
        Assert.Null(state.Warning);
        Assert.Equal("format 2.x", state.Detail);
    }

    [Fact]
    public void Wsl_path_conversion()
    {
        Assert.Equal("/mnt/c/Users/max.muster/AppData/Local/SnowMcp/current/snow-mcp.exe",
            ClientSetupService.ToWslPath(@"C:\Users\max.muster\AppData\Local\SnowMcp\current\snow-mcp.exe"));
        Assert.Equal("/mnt/d/tools/snow-mcp.exe", ClientSetupService.ToWslPath(@"D:\tools\snow-mcp.exe"));
        Assert.Equal("relative/snow-mcp.exe", ClientSetupService.ToWslPath(@"relative\snow-mcp.exe"));
    }

    [Fact]
    public void Wsl_entry_uses_mnt_path()
    {
        var s = _p.Clients;
        var entry = s.OpenCodeWslEntry();
        Assert.Equal(s.OpenCodeWslExePath, entry["command"]![0]!.GetValue<string>());
        Assert.Equal("--stdio", entry["command"]![1]!.GetValue<string>());
        Assert.True(entry["enabled"]!.GetValue<bool>());
    }

    [Fact]
    public void Page_has_three_tools_with_cli_first()
    {
        var vm = _p.Page();
        Assert.Equal(
            [("Claude Code", "Claude Desktop"), ("Copilot CLI", "VS Code"), ("OpenCode", "OpenCode Desktop")],
            vm.Tools.Select(t => (t.Cli.Name, t.Desktop.Name)));
        Assert.All(vm.Tools, t => Assert.Same(t.Cli, t.Active));
        Assert.All(vm.Tools, t => Assert.Equal(("CLI", "Desktop"), (t.Cli.Badge, t.Desktop.Badge)));

        var claude = vm.Tools[0];
        claude.ShowDesktopCommand.Execute(null);
        Assert.True(claude.IsDesktop);
        Assert.Same(claude.Desktop, claude.Active);
        claude.ShowCliCommand.Execute(null);
        Assert.Same(claude.Cli, claude.Active);
    }

    [Fact]
    public void Page_prompt_is_folded_and_copy_works_folded()
    {
        var vm = _p.Page();
        var copilot = vm.Tools[1].Cli;
        Assert.False(copilot.IsPromptOpen);
        Assert.Equal("Show prompt", copilot.PromptToggleText);

        copilot.CopyPromptCommand!.Execute(null);
        Assert.Equal(_p.Clients.Prompt(ClientKind.CopilotCli), _p.Dialogs.Clipboard);

        copilot.TogglePromptCommand.Execute(null);
        Assert.True(copilot.IsPromptOpen);
        Assert.Equal("Hide prompt", copilot.PromptToggleText);
    }

    [Fact]
    public void Page_opencode_wsl_switch()
    {
        var vm = _p.Page();
        var openCode = vm.Tools[2].Cli;
        Assert.True(openCode.HasPlatformSwitch);
        Assert.True(openCode.IsWindows);
        Assert.Contains(_p.Clients.ExePath.Replace("\\", "\\\\", StringComparison.Ordinal), openCode.Snippet, StringComparison.Ordinal);

        openCode.ShowWslCommand!.Execute(null);
        Assert.True(openCode.IsWsl);
        Assert.Contains(_p.Clients.OpenCodeWslExePath, openCode.Snippet, StringComparison.Ordinal);
        Assert.Equal(_p.Clients.OpenCodeWslPrompt(), openCode.Prompt);
        Assert.Equal(["Copy JSON"], openCode.Actions.Select(a => a.Text));
        Assert.Equal("copy to set up", openCode.Status.Text);

        openCode.CopyPromptCommand!.Execute(null);
        Assert.Equal(_p.Clients.OpenCodeWslPrompt(), _p.Dialogs.Clipboard);

        openCode.ShowWindowsCommand!.Execute(null);
        Assert.Equal("not set up", openCode.Status.Text);
    }

    [Fact]
    public void Page_opencode_desktop_has_no_prompt_and_mirrors_status()
    {
        var vm = _p.Page();
        var desktop = vm.Tools[2].Desktop;
        Assert.True(desktop.IsInfoOnly);
        Assert.False(desktop.HasPrompt);
        Assert.Null(desktop.Snippet);
        Assert.Equal(ClientsViewModel.OpenCodeDesktopText, desktop.Location);
        Assert.DoesNotContain(desktop, vm.Cards);
        Assert.Equal(("uses OpenCode config", "n"), (desktop.Status.Text, desktop.Status.Tone));

        _p.Clients.WriteOpenCode();
        vm.Refresh();
        Assert.Equal(("uses OpenCode config", "g"), (desktop.Status.Text, desktop.Status.Tone));
    }

    [Fact]
    public void Write_shows_added_with_backup_and_not_added_on_invalid_file()
    {
        var vm = _p.Page();
        var desktop = vm.Tools[0].Desktop;
        var write = desktop.Actions.Single(a => a.Text == "Write to config").Command;

        write.Execute(null);
        Assert.Equal(("Added", false), (_p.Dialogs.LastTitle, _p.Dialogs.LastWasError));
        Assert.Equal($"Added to\n{_p.Clients.ClaudeDesktopConfig}\n\nRestart the client so it loads the server.", _p.Dialogs.LastText);
        Assert.Equal(("set up", "g"), (desktop.Status.Text, desktop.Status.Tone));

        write.Execute(null);
        Assert.Equal("Added", _p.Dialogs.LastTitle);
        Assert.Matches(@"\nBackup: claude_desktop_config\.json\.snow-mcp-backup-\d{14}\nRestart the client so it loads the server\.$", _p.Dialogs.LastText);

        File.WriteAllText(_p.Clients.ClaudeDesktopConfig, "{ \"mcpServers\": ");
        write.Execute(null);
        Assert.Equal(("Not added", true), (_p.Dialogs.LastTitle, _p.Dialogs.LastWasError));
        Assert.StartsWith("The file was not changed.\n", _p.Dialogs.LastText, StringComparison.Ordinal);
        Assert.Contains("not valid JSON", _p.Dialogs.LastText, StringComparison.Ordinal);
        Assert.Equal("{ \"mcpServers\": ", File.ReadAllText(_p.Clients.ClaudeDesktopConfig));
        Assert.Equal(("File faulty", "r"), (desktop.Status.Text, desktop.Status.Tone));
    }

    [Fact]
    public void Workspace_outside_profile_shows_not_added()
    {
        var vm = _p.Page();
        var workspace = vm.Tools[1].Desktop.Actions.Single(a => a.Text == "Workspace .vscode/mcp.json …").Command;
        _p.Dialogs.Folder = Path.Join(_p.Dir, "outside");
        workspace.Execute(null);
        Assert.Equal(("Not added", true), (_p.Dialogs.LastTitle, _p.Dialogs.LastWasError));
        Assert.Equal(ClientSetupService.WorkspaceOutsideProfile, _p.Dialogs.LastText);
        Assert.False(Directory.Exists(Path.Join(_p.Dir, "outside", ".vscode")));

        _p.Dialogs.Folder = Path.Join(_p.Profile, "work", "demo");
        workspace.Execute(null);
        Assert.Equal("Added", _p.Dialogs.LastTitle);
        Assert.True(File.Exists(Path.Join(_p.Profile, "work", "demo", ".vscode", "mcp.json")));
    }

    [Fact]
    public void No_side_offers_remove_entry()
    {
        var vm = _p.Page();
        var sides = vm.Tools.SelectMany(t => new[] { t.Cli, t.Desktop }).ToList();
        Assert.Equal(6, sides.Count);
        Assert.All(sides, c => Assert.DoesNotContain(c.WindowsActions.Concat(c.WslActions), a => a.Text.Contains("Remove", StringComparison.OrdinalIgnoreCase)));
    }
}
