using SnowMcp.Core.Session;
using SnowMcp.Manager.Core.Settings;

namespace SnowMcp.Tests;

/// <summary>Spec connection-page "Settings are written in place".</summary>
public sealed class SettingsWriterTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("snowmcp-writer-").FullName;

    public void Dispose() => Directory.Delete(_dir, true);

    private string File => Path.Combine(_dir, "SnowMcp", "settings.json");

    [Fact]
    public void Other_keys_kept()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(File)!);
        System.IO.File.WriteAllText(File, """
            {
              // my instance
              "instanceUrl": "https://old.example.local",
              "testing": { "approvalSeconds": 5 }
            }
            """);

        Assert.Null(new SettingsWriter(File).Save("https://snow.example.local", "esc"));

        var text = System.IO.File.ReadAllText(File);
        Assert.Contains("// my instance", text, StringComparison.Ordinal);
        Assert.Contains("""
              "testing": { "approvalSeconds": 5 }
            """, text, StringComparison.Ordinal);
        Assert.True(text.IndexOf("instanceUrl", StringComparison.Ordinal) < text.IndexOf("testing", StringComparison.Ordinal));
        var settings = SnowSettings.Load(File);
        Assert.Equal(new Uri("https://snow.example.local/"), settings.Instance);
        Assert.Equal("esc", settings.PortalPath);
        Assert.Equal(TimeSpan.FromSeconds(5), settings.Timing.Approval);
        Assert.Equal(["settings.json"], Directory.GetFiles(Path.GetDirectoryName(File)!).Select(Path.GetFileName));
    }

    [Fact]
    public void Missing_folder_and_file_are_created()
    {
        Assert.Null(new SettingsWriter(File).Save("https://snow.example.local", "sp"));
        var settings = SnowSettings.Load(File);
        Assert.Equal(new Uri("https://snow.example.local/sp"), settings.PortalUrl);
        Assert.Equal(["settings.json"], Directory.GetFiles(Path.GetDirectoryName(File)!).Select(Path.GetFileName));
    }

    [Fact]
    public void Broken_file()
    {
        Directory.CreateDirectory(Path.GetDirectoryName(File)!);
        System.IO.File.WriteAllText(File, "{ \"instanceUrl\": ");

        var error = new SettingsWriter(File).Save("https://snow.example.local", "sp");

        Assert.StartsWith("Settings not saved: ", error, StringComparison.Ordinal);
        Assert.True(error!.Length > "Settings not saved: ".Length);
        Assert.Equal("{ \"instanceUrl\": ", System.IO.File.ReadAllText(File));
        Assert.Equal(["settings.json"], Directory.GetFiles(Path.GetDirectoryName(File)!).Select(Path.GetFileName));
    }
}
