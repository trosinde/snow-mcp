using SnowMcp.Core.Session;

namespace SnowMcp.Tests;

public sealed class SettingsTests : IDisposable
{
    private readonly string _dir = Directory.CreateTempSubdirectory("snowmcp-settings-").FullName;

    public void Dispose() => Directory.Delete(_dir, true);

    private SnowSettings Load(string json)
    {
        var path = Path.Combine(_dir, "settings.json");
        File.WriteAllText(path, json);
        return SnowSettings.Load(path);
    }

    [Fact]
    public void Missing_file_has_no_instance()
    {
        var s = SnowSettings.Load(Path.Combine(_dir, "none.json"));
        Assert.Null(s.Instance);
        Assert.Null(s.PortalUrl);
    }

    [Fact]
    public void Without_instanceUrl_there_is_no_instance() => Assert.Null(Load("""{ "portalPath": "sp" }""").Instance);

    [Fact]
    public void Broken_json_has_no_instance() => Assert.Null(Load("{ instanceUrl").Instance);

    [Fact]
    public void Https_instance_and_default_portal()
    {
        var s = Load("""{ "instanceUrl": "https://snow.example.local/" }""");
        Assert.Equal(new Uri("https://snow.example.local/"), s.Instance);
        Assert.Equal(new Uri("https://snow.example.local/sp"), s.PortalUrl);
        Assert.Equal(SessionTiming.Default, s.Timing);
    }

    [Theory]
    [InlineData("http://snow.example.local")]
    [InlineData("https://snow.example.local/sp")]
    [InlineData("https://snow.example.local/?x=1")]
    [InlineData("https://user@snow.example.local")]
    [InlineData("not a url")]
    public void Invalid_instance_is_refused(string url) =>
        Assert.Null(Load($$"""{ "instanceUrl": "{{url}}" }""").Instance);

    [Fact]
    public void Http_on_loopback_only_with_the_test_switch()
    {
        Assert.Null(Load("""{ "instanceUrl": "http://127.0.0.1:5000" }""").Instance);
        var s = Load("""{ "instanceUrl": "http://127.0.0.1:5000", "testing": { "allowLoopbackHttp": true } }""");
        Assert.Equal(new Uri("http://127.0.0.1:5000/"), s.Instance);
        Assert.Null(Load("""{ "instanceUrl": "http://snow.example.local", "testing": { "allowLoopbackHttp": true } }""").Instance);
    }

    [Fact]
    public void Loopback_flag_is_exposed()
    {
        Assert.False(Load("""{ "instanceUrl": "https://snow.example.local" }""").AllowLoopbackHttp);
        var s = Load("""{ "testing": { "allowLoopbackHttp": true } }""");
        Assert.True(s.AllowLoopbackHttp);
        Assert.Equal(new Uri("http://127.0.0.1:5000/"), SnowSettings.ParseInstance("http://127.0.0.1:5000", s.AllowLoopbackHttp));
        Assert.Null(SnowSettings.ParseInstance("http://127.0.0.1:5000", allowLoopbackHttp: false));
        Assert.True(SnowSettings.IsPortalPath("esc_2-x"));
        Assert.False(SnowSettings.IsPortalPath("sp/x"));
        Assert.False(SnowSettings.IsPortalPath(new string('a', 41)));
    }

    [Fact]
    public void Testing_section_shortens_the_times()
    {
        var s = Load("""{ "instanceUrl": "https://snow.example.local", "testing": { "idleSeconds": 3, "lastClientSeconds": 2, "signInGraceSeconds": 1, "signInTimeoutSeconds": 4 } }""");
        Assert.Equal(new SessionTiming(TimeSpan.FromSeconds(1), TimeSpan.FromSeconds(4), TimeSpan.FromSeconds(3), TimeSpan.FromSeconds(2)), s.Timing);
    }

    [Fact]
    public void Portal_path_is_checked()
    {
        Assert.Equal(new Uri("https://snow.example.local/esc"), Load("""{ "instanceUrl": "https://snow.example.local", "portalPath": "esc" }""").PortalUrl);
        Assert.Equal(new Uri("https://snow.example.local/sp"), Load("""{ "instanceUrl": "https://snow.example.local", "portalPath": "../x" }""").PortalUrl);
    }

    [Fact]
    public void Environment_overrides_the_folders()
    {
        Environment.SetEnvironmentVariable("SNOWMCP_DATA", _dir);
        Environment.SetEnvironmentVariable("SNOWMCP_SETTINGS", Path.Combine(_dir, "s.json"));
        try
        {
            var paths = SnowMcp.Core.AppPaths.FromEnvironment();
            Assert.Equal(Path.Combine(_dir, "EdgeProfile"), paths.EdgeProfileDirectory);
            Assert.Equal(Path.Combine(_dir, "s.json"), paths.SettingsFile);
        }
        finally
        {
            Environment.SetEnvironmentVariable("SNOWMCP_DATA", null);
            Environment.SetEnvironmentVariable("SNOWMCP_SETTINGS", null);
        }
    }
}
