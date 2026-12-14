using SnowMcp.Manager.Core.Clients;

namespace SnowMcp.Tests;

/// <summary>Copied from AzDO MCP's ClientPromptTests (state a91f09b), renamed to Snow MCP.</summary>
public sealed class ClientPromptTests : IDisposable
{
    private static readonly ClientKind[] All = [ClientKind.ClaudeCode, ClientKind.ClaudeDesktop, ClientKind.CopilotCli, ClientKind.VsCode, ClientKind.OpenCode];

    private readonly ClientTestProfile _p = new();

    public void Dispose() => _p.Dispose();

    [Fact]
    public void Claude_code_prompt_runs_add_and_checks_list()
    {
        var s = _p.Clients;
        var p = s.Prompt(ClientKind.ClaudeCode);
        Assert.Contains(s.ClaudeCodeCommand, p);
        Assert.Contains("claude mcp list", p);
        Assert.EndsWith("Do not add any tokens, cookies, headers or URLs – Snow MCP Manager manages the ServiceNow session.", p, StringComparison.Ordinal);
        Assert.Equal("Paste into Claude Code", ClientSetupService.PromptTarget(ClientKind.ClaudeCode));
    }

    [Fact]
    public void Opencode_prompt_checks_version_and_keeps_both_formats()
    {
        var s = _p.Clients;
        var p = s.Prompt(ClientKind.OpenCode);
        Assert.StartsWith("First run opencode --version.", p, StringComparison.Ordinal);
        Assert.Contains(s.OpenCodeConfig, p);
        Assert.Contains("\"servicenow\": " + s.OpenCodeEntry().ToJsonString(), p);
        Assert.Contains("\"type\":\"local\"", p);
        Assert.Contains("with OpenCode 2.x under “mcp” → “servers”", p);
        Assert.Contains("Do not move other servers between the two levels.", p);
        Assert.DoesNotContain("move its entries up", p);
        Assert.Contains("backup copy", p);
    }

    [Fact]
    public void Opencode_wsl_prompt_uses_mnt_path()
    {
        var s = _p.Clients;
        var p = s.OpenCodeWslPrompt();
        Assert.Contains("~/.config/opencode/opencode.json in WSL", p);
        Assert.Contains(s.OpenCodeWslExePath, p);
        Assert.Contains("opencode --version", p);
    }

    [Fact]
    public void Copilot_cli_prompt_runs_add_and_checks_list()
    {
        var s = _p.Clients;
        var p = s.Prompt(ClientKind.CopilotCli);
        Assert.Contains(s.CopilotCliCommand, p);
        Assert.Contains("~/.copilot/mcp-config.json", p);
        Assert.Contains("copilot mcp list", p);
        Assert.Contains("tokens", p);
        Assert.EndsWith("Do not add any tokens, cookies, headers or URLs – Snow MCP Manager manages the ServiceNow session.", p, StringComparison.Ordinal);
        Assert.Equal("Paste into Copilot CLI", ClientSetupService.PromptTarget(ClientKind.CopilotCli));
        Assert.Equal("Paste into Copilot Chat in agent mode", ClientSetupService.PromptTarget(ClientKind.VsCode));
    }

    [Fact]
    public void Desktop_prompt_is_for_an_assistant_with_file_access()
    {
        var s = _p.Clients;
        Assert.Equal("for an assistant with file access (e.g. Claude Code)", ClientSetupService.PromptTarget(ClientKind.ClaudeDesktop));
        var p = s.Prompt(ClientKind.ClaudeDesktop);
        Assert.Contains("claude_desktop_config.json", p);
        Assert.Contains("“mcpServers”", p);
        Assert.Contains("(no tokens, cookies, headers, URLs or other servers either)", p);
    }

    [Fact]
    public void Vscode_prompt_uses_user_mcp_json()
    {
        var s = _p.Clients;
        var p = s.Prompt(ClientKind.VsCode);
        Assert.Contains(s.VsCodeUserConfig, p);
        Assert.Contains("\"type\":\"stdio\"", p);
        Assert.Contains("“MCP: List Servers”", p);
    }

    [Fact]
    public void Prompts_contain_no_instance_url_or_session_data()
    {
        _p.WriteSettings();
        var vm = _p.Page();
        foreach (var prompt in vm.Cards.Select(c => c.Prompt).Append(_p.Clients.OpenCodeWslPrompt()))
        {
            Assert.DoesNotContain("snow.example.local", prompt);
            Assert.DoesNotContain("http", prompt);
            Assert.DoesNotContain("g_ck", prompt);
            Assert.Contains("tokens", prompt);
        }
    }

    [Fact]
    public void Test_question_is_pending_approvals()
    {
        const string Expected = "Test question after the restart: “Do I have pending approvals in ServiceNow?”";
        Assert.Equal(Expected, ClientSetupService.TestQuestion());
        Assert.All(_p.Page().Cards, c => Assert.Equal(Expected, c.TestQuestion));
    }

    [Fact]
    public void Copy_prompt_puts_it_on_the_clipboard()
    {
        var vm = _p.Page();
        var card = vm.Cards.Single(c => c.Kind == ClientKind.OpenCode);
        card.CopyPromptCommand!.Execute(null);
        Assert.Equal(card.Prompt, _p.Dialogs.Clipboard);
    }

    [Fact]
    public void Opencode_servers_block_is_valid_and_duplicate_is_flagged()
    {
        var path = _p.Clients.OpenCodeConfig;
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        File.WriteAllText(path, """
            { "mcp": { "servers": { "servicenow": { "type": "local", "command": ["snow-mcp.exe", "--stdio"] }, "other": { "type": "local" } } } }
            """);
        var state = _p.Clients.Detect(ClientKind.OpenCode);
        Assert.True(state.IsConfigured);
        Assert.Null(state.Warning);
        Assert.Equal("format 2.x", state.Detail);
        var card = _p.Page().Cards.Single(c => c.Kind == ClientKind.OpenCode);
        Assert.Equal(("set up · format 2.x", "g"), (card.Status.Text, card.Status.Tone));

        File.WriteAllText(path, """
            { "mcp": { "servicenow": { "type": "local", "command": ["snow-mcp.exe", "--stdio"] }, "servers": { "servicenow": { "type": "local", "command": ["snow-mcp.exe", "--stdio"] } } } }
            """);
        Assert.Equal(ClientSetupService.OpenCodeDuplicateWarning, _p.Clients.Detect(ClientKind.OpenCode).Warning);
        Assert.Equal("“servicenow” is under “mcp” and under “mcp” → “servers” – keep one", ClientSetupService.OpenCodeDuplicateWarning);
        card = _p.Page().Cards.Single(c => c.Kind == ClientKind.OpenCode);
        Assert.Equal(("check", "y"), (card.Status.Text, card.Status.Tone));
        Assert.Equal(ClientSetupService.OpenCodeDuplicateWarning, card.Warning);
    }

    [Fact]
    public void Every_client_has_a_prompt()
    {
        var s = _p.Clients;
        Assert.All(All, k => Assert.Contains("servicenow", s.Prompt(k)));
    }
}
