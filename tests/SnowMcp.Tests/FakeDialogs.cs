using SnowMcp.Manager.Core.Platform;

namespace SnowMcp.Tests;

/// <summary>
/// Dialogs for view model tests (as AzDO MCP's FakeDialogs): answers confirmations with <see cref="Answer"/> and
/// records them, the last dialog, the picked folder and the clipboard.
/// </summary>
internal sealed class FakeDialogs : IDialogs
{
    public bool Answer { get; set; }

    public List<(string Title, string Message, string Confirm)> Asked { get; } = [];

    public string? Folder { get; set; }

    public string? Clipboard { get; private set; }

    public string? LastTitle { get; private set; }

    public string? LastText { get; private set; }

    public bool LastWasError { get; private set; }

    public bool Confirm(string title, string message) => Confirm(title, message, "OK");

    public bool Confirm(string title, string message, string confirmText)
    {
        Asked.Add((title, message, confirmText));
        Record(title, message, false);
        return Answer;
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
