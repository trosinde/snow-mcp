namespace SnowMcp.Manager.Core.Platform;

/// <summary>Dialogs and shell actions of the Manager, so view models stay testable on Linux (copied from AzDO MCP).</summary>
public interface IDialogs
{
    bool Confirm(string title, string message);

    void Info(string title, string message);

    void ShowError(string title, string message);

    string? SaveFile(string title, string defaultName, string filter);

    string? PickFolder(string title);

    void OpenUrl(string url);

    void OpenFolder(string path);

    void CopyText(string text);
}
