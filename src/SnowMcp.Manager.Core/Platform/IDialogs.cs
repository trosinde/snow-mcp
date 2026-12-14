namespace SnowMcp.Manager.Core.Platform;

/// <summary>Dialogs and shell actions of the Manager, so view models stay testable on Linux (copied from AzDO MCP).</summary>
public interface IDialogs
{
    bool Confirm(string title, string message);

    /// <summary>Question whose confirm button reads <paramref name="confirmText"/>; the other button is Cancel.</summary>
    bool Confirm(string title, string message, string confirmText) => Confirm(title, message);

    void Info(string title, string message);

    void ShowError(string title, string message);

    string? SaveFile(string title, string defaultName, string filter);

    string? PickFolder(string title);

    void OpenUrl(string url);

    void OpenFolder(string path);

    void CopyText(string text);
}
