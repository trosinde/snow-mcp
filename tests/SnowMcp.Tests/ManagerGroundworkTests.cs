using System.Text.Json.Nodes;
using SnowMcp.Manager.Core.Clients;
using SnowMcp.Manager.Core.Platform;
using SnowMcp.Manager.Core.ViewModels;

namespace SnowMcp.Tests;

public class ManagerGroundworkTests
{
    [Fact]
    public void Jsonc_empty_file_gets_entry()
    {
        var text = JsoncEditor.SetProperty("", ["mcpServers", "servicenow"], new JsonObject { ["command"] = "x" });
        Assert.Equal("x", JsonNode.Parse(text)!["mcpServers"]!["servicenow"]!["command"]!.GetValue<string>());
    }

    [Fact]
    public void Jsonc_keeps_comments_and_other_keys()
    {
        const string Text = """
            {
              // my instance
              "instanceUrl": "https://snow.example.local",
              "testing": { "approvalSeconds": 5 }
            }
            """;
        var text = JsoncEditor.SetProperty(Text, ["portalPath"], JsonValue.Create("esc"));
        Assert.Contains("// my instance", text, StringComparison.Ordinal);
        var json = JsoncEditor.Parse(text)!;
        Assert.Equal("esc", (string?)json["portalPath"]);
        Assert.Equal(5, (int)json["testing"]!["approvalSeconds"]!);
    }

    [Fact]
    public void Pill_tones()
    {
        StatusLevel?[] levels = [StatusLevel.Ok, StatusLevel.Warning, StatusLevel.Error, null];
        Assert.Equal(["g", "y", "r", "n"], levels.Select(l => new Pill("x", l).Tone));
    }

    [Fact]
    public void Pages_switch_with_the_navigation()
    {
        var other = new object();
        var vm = new MainViewModel(null!, [new PageEntry(new NavItem("connection", "Connection", "plug"), other), MainViewModel.CatalogPage(null!)], MainViewModel.CatalogKey);
        Assert.Equal(["Connection", "Catalog & permissions"], vm.NavItems.Select(n => n.Title));
        Assert.Equal(MainViewModel.CatalogKey, vm.Current.Key);
        var changed = new List<string?>();
        vm.PropertyChanged += (_, e) => changed.Add(e.PropertyName);
        vm.Current = vm.NavItems[0];
        Assert.Same(other, vm.Page);
        Assert.Contains(nameof(MainViewModel.Page), changed);
        Assert.Same(other, vm.PageFor("connection"));
    }
}
