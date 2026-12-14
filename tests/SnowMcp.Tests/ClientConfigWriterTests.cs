using System.Text.Json.Nodes;
using SnowMcp.Manager.Core.Clients;

namespace SnowMcp.Tests;

/// <summary>Copied from AzDO MCP's ClientConfigWriterTests (state a91f09b), renamed to Snow MCP.</summary>
public sealed class ClientConfigWriterTests : IDisposable
{
    private readonly ClientTestProfile _p = new();

    public void Dispose() => _p.Dispose();

    [Fact]
    public void Installed_path_is_stable_path()
    {
        var s = _p.Clients;
        Assert.Equal(Path.Combine(_p.Profile, "Local", "SnowMcp", "current", "snow-mcp.exe"), s.ExePath);
        Assert.True(_p.Env.IsInstalled);
    }

    [Fact]
    public void Claude_desktop_keeps_other_servers_and_backs_up()
    {
        var s = _p.Clients;
        Directory.CreateDirectory(Path.GetDirectoryName(s.ClaudeDesktopConfig)!);
        File.WriteAllText(s.ClaudeDesktopConfig, """
            {
              "mcpServers": {
                "other": { "command": "other.exe" }
              },
              "theme": "dark"
            }
            """);
        Assert.False(s.Detect(ClientKind.ClaudeDesktop).IsConfigured);

        var r = s.WriteClaudeDesktop();
        var json = JsonNode.Parse(File.ReadAllText(s.ClaudeDesktopConfig))!;
        Assert.Equal("other.exe", json["mcpServers"]!["other"]!["command"]!.GetValue<string>());
        Assert.Equal(s.ExePath, json["mcpServers"]!["servicenow"]!["command"]!.GetValue<string>());
        Assert.Equal("--stdio", json["mcpServers"]!["servicenow"]!["args"]![0]!.GetValue<string>());
        Assert.Equal("dark", json["theme"]!.GetValue<string>());
        Assert.NotNull(r.BackupPath);
        Assert.Matches(@"\.snow-mcp-backup-\d{14}$", r.BackupPath);
        Assert.DoesNotContain("servicenow", File.ReadAllText(r.BackupPath!));
        Assert.False(File.Exists(s.ClaudeDesktopConfig + ".snow-mcp-tmp"));
        Assert.True(s.Detect(ClientKind.ClaudeDesktop).IsConfigured);
    }

    [Fact]
    public void Writing_twice_replaces_entry()
    {
        var s = _p.Clients;
        s.WriteClaudeDesktop();
        s.WriteClaudeDesktop();
        var json = JsonNode.Parse(File.ReadAllText(s.ClaudeDesktopConfig))!;
        Assert.Single(json["mcpServers"]!.AsObject());
    }

    [Fact]
    public void Opencode_jsonc_comments_are_kept()
    {
        var s = _p.Clients;
        Directory.CreateDirectory(Path.GetDirectoryName(s.OpenCodeConfig)!);
        File.WriteAllText(s.OpenCodeConfig, """
            {
              // my comment
              "$schema": "https://opencode.ai/config.json",
              /* block comment */
              "mcp": {
                "other": { "type": "local", "command": ["x"] } // inline
              }
            }
            """);
        s.WriteOpenCode();
        var text = File.ReadAllText(s.OpenCodeConfig);
        Assert.Contains("// my comment", text);
        Assert.Contains("/* block comment */", text);
        Assert.Contains("// inline", text);
        var json = JsoncEditor.Parse(text)!;
        Assert.Equal("local", json["mcp"]!["servicenow"]!["type"]!.GetValue<string>());
        Assert.Equal(s.ExePath, json["mcp"]!["servicenow"]!["command"]![0]!.GetValue<string>());
        Assert.NotNull(json["mcp"]!["other"]);
        Assert.True(s.Detect(ClientKind.OpenCode).IsConfigured);
    }

    [Fact]
    public void Vscode_user_and_workspace()
    {
        var s = _p.Clients;
        s.WriteVsCode();
        Assert.Equal("stdio", JsonNode.Parse(File.ReadAllText(s.VsCodeUserConfig))!["servers"]!["servicenow"]!["type"]!.GetValue<string>());

        var ws = Path.Combine(_p.Profile, "ws");
        Directory.CreateDirectory(ws);
        var r = s.WriteVsCode(ws);
        Assert.Equal(Path.Combine(ws, ".vscode", "mcp.json"), r.Path);
        Assert.Null(r.BackupPath);
        Assert.NotNull(JsonNode.Parse(File.ReadAllText(r.Path))!["servers"]!["servicenow"]);
    }

    [Fact]
    public void Workspace_outside_profile_is_not_written()
    {
        var s = _p.Clients;
        var ws = Path.Combine(_p.Dir, "outside");
        Directory.CreateDirectory(ws);
        var ex = Assert.Throws<UnauthorizedAccessException>(() => s.WriteVsCode(ws));
        Assert.Equal("The workspace folder must be inside your user profile. Copy the entry instead.", ex.Message);
        Assert.False(Directory.Exists(Path.Combine(ws, ".vscode")));

        // A sibling folder whose name starts with the profile name is outside as well.
        var lookalike = _p.Profile + "-other";
        Directory.CreateDirectory(lookalike);
        Assert.Throws<UnauthorizedAccessException>(() => s.WriteVsCode(lookalike));
        Assert.Throws<UnauthorizedAccessException>(() => s.WriteVsCode(Path.Combine(_p.Profile, "..", "outside")));
        Assert.False(Directory.Exists(Path.Combine(lookalike, ".vscode")));
    }

    [Fact]
    public void Invalid_file_is_not_written()
    {
        var s = _p.Clients;
        Directory.CreateDirectory(Path.GetDirectoryName(s.ClaudeDesktopConfig)!);
        File.WriteAllText(s.ClaudeDesktopConfig, "{ \"mcpServers\": ");
        var ex = Assert.Throws<ClientConfigException>(() => s.WriteClaudeDesktop());
        Assert.Contains("not valid JSON", ex.Message);
        Assert.Equal("{ \"mcpServers\": ", File.ReadAllText(s.ClaudeDesktopConfig));
        Assert.Empty(Directory.EnumerateFiles(Path.GetDirectoryName(s.ClaudeDesktopConfig)!, "*backup*"));
    }

    [Fact]
    public void No_secret_or_url_in_client_configs()
    {
        _p.WriteSettings();
        var s = _p.Clients;
        s.WriteClaudeDesktop();
        s.WriteOpenCode();
        s.WriteVsCode();
        s.WriteCopilotCli();
        foreach (var f in new[] { s.ClaudeDesktopConfig, s.OpenCodeConfig, s.VsCodeUserConfig, s.CopilotCliConfig })
        {
            var text = File.ReadAllText(f);
            Assert.DoesNotContain("snow.example.local", text);
            Assert.DoesNotContain("http", text);
            Assert.DoesNotContain("cookie", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("token", text, StringComparison.OrdinalIgnoreCase);
            Assert.DoesNotContain("\"env\"", text);
        }
    }

    [Fact]
    public void Claude_code_command_and_cli_detection()
    {
        var s = _p.Clients;
        Assert.Equal($"claude mcp add --scope user servicenow -- \"{s.ExePath}\" --stdio", s.ClaudeCodeCommand);
        Assert.Null(ClientSetupService.FindClaudeCli(_p.Dir));
        File.WriteAllText(Path.Combine(_p.Dir, "claude.cmd"), "");
        Assert.Equal(Path.Combine(_p.Dir, "claude.cmd"), ClientSetupService.FindClaudeCli(_p.Dir));
    }

    [Fact]
    public void Claude_code_detected_from_user_config()
    {
        var s = _p.Clients;
        File.WriteAllText(s.ClaudeCodeConfig, new JsonObject { ["mcpServers"] = new JsonObject { ["servicenow"] = new JsonObject { ["type"] = "stdio", ["command"] = s.ExePath, ["args"] = new JsonArray("--stdio") } } }.ToJsonString());
        Assert.True(s.Detect(ClientKind.ClaudeCode).IsConfigured);
    }

    [Fact]
    public void Clients_page_copy_command_and_status()
    {
        var vm = _p.Page();
        Assert.Equal(["Claude Code", "Claude Desktop", "Copilot CLI", "VS Code", "OpenCode"], vm.Cards.Select(c => c.Name));
        Assert.Equal(["Claude", "GitHub Copilot", "OpenCode"], vm.Tools.Select(t => t.Name));
        Assert.All(vm.Cards, c => Assert.Equal("not set up", c.Status.Text));
        vm.Cards[0].Actions.Single(a => a.Text == "Copy command").Command.Execute(null);
        Assert.Equal(_p.Clients.ClaudeCodeCommand, _p.Dialogs.Clipboard);
        vm.Cards[1].Actions[0].Command.Execute(null);
        Assert.Equal("set up", vm.Cards[1].Status.Text);
        Assert.Equal(@"%LOCALAPPDATA%\SnowMcp\current\snow-mcp.exe", vm.ExeDisplayPath.Replace('/', '\\'));
    }

    [Fact]
    public void Empty_file_gets_entry()
    {
        var text = JsoncEditor.SetProperty("", ["mcpServers", "servicenow"], new JsonObject { ["command"] = "x" });
        Assert.Equal("x", JsonNode.Parse(text)!["mcpServers"]!["servicenow"]!["command"]!.GetValue<string>());
    }
}
