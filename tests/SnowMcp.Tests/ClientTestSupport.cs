using SnowMcp.Manager.Core.Clients;
using SnowMcp.Manager.Core.Platform;
using SnowMcp.Manager.Core.ViewModels;

namespace SnowMcp.Tests;

/// <summary>Dialogs for view model tests: records the clipboard and the last dialog (as AzDO MCP's FakeDialogs).</summary>
internal sealed class FakeDialogs : IDialogs
{
    public bool ConfirmAnswer { get; set; } = true;

    public string? Folder { get; set; }

    public string? Clipboard { get; private set; }

    public string? LastTitle { get; private set; }

    public string? LastText { get; private set; }

    public bool LastWasError { get; private set; }

    public bool Confirm(string title, string message)
    {
        Record(title, message, false);
        return ConfirmAnswer;
    }

    public void Info(string title, string message) => Record(title, message, false);

    public void ShowError(string title, string message) => Record(title, message, true);

    public string? SaveFile(string title, string defaultName, string filter) => null;

    public string? PickFolder(string title) => Folder;

    public void OpenUrl(string url)
    {
    }

    public void OpenFolder(string path)
    {
    }

    public void CopyText(string text) => Clipboard = text;

    private void Record(string title, string message, bool error) => (LastTitle, LastText, LastWasError) = (title, message, error);
}

/// <summary>A temp user profile with the Manager installed in %LOCALAPPDATA%\SnowMcp\current (as AzDO MCP's ManagerHarness).</summary>
internal sealed class ClientTestProfile : IDisposable
{
    public ClientTestProfile()
    {
        Dir = Directory.CreateTempSubdirectory("snowmcp-clients-").FullName;
        Profile = Path.Join(Dir, "profile");
        Directory.CreateDirectory(Profile);
        Env = new ManagerEnvironment
        {
            LocalAppData = Path.Join(Profile, "Local"),
            AppData = Path.Join(Profile, "Roaming"),
            UserProfile = Profile,
            AppDirectory = Path.Join(Profile, "Local", "SnowMcp", "current"),
        };
        Clients = new ClientSetupService(Env);
    }

    /// <summary>Temp root; <see cref="Profile"/> lies inside it, so folders next to the profile are outside it.</summary>
    public string Dir { get; }

    public string Profile { get; }

    public ManagerEnvironment Env { get; }

    public ClientSetupService Clients { get; }

    public FakeDialogs Dialogs { get; } = new();

    public ClientsViewModel Page() => new(Clients, Dialogs);

    /// <summary>Writes Snow MCP settings with the placeholder instance into the profile.</summary>
    public void WriteSettings()
    {
        var dir = Path.Join(Env.AppData, "SnowMcp");
        Directory.CreateDirectory(dir);
        File.WriteAllText(Path.Join(dir, "settings.json"), """{ "instanceUrl": "https://snow.example.local" }""");
    }

    public void Dispose() => Directory.Delete(Dir, true);
}
