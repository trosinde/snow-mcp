using System.Text.Json.Nodes;
using SnowMcp.Manager.Core.Clients;

namespace SnowMcp.Manager.Core.Settings;

/// <summary>
/// Writes <c>instanceUrl</c> and <c>portalPath</c> into <c>settings.json</c> (design D3 of add-connection-page): only
/// these two values change, every other key, its order and the comments stay. Written through a temp file in the
/// same folder; a file that is not valid JSON is left untouched.
/// </summary>
public sealed class SettingsWriter(string file)
{
    public const string NotSaved = "Settings not saved: ";

    public string File => file;

    /// <returns>Null when saved, otherwise <c>Settings not saved: &lt;cause&gt;</c>.</returns>
    public string? Save(string instanceUrl, string portalPath)
    {
        var temp = file + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(file))!);
            var text = System.IO.File.Exists(file) ? System.IO.File.ReadAllText(file) : "";
            // New keys go in first, so set the portal path first and the URL ends up on top.
            text = JsoncEditor.SetProperty(text, ["portalPath"], JsonValue.Create(portalPath));
            text = JsoncEditor.SetProperty(text, ["instanceUrl"], JsonValue.Create(instanceUrl));
            System.IO.File.WriteAllText(temp, text);
            System.IO.File.Move(temp, file, overwrite: true);
            return null;
        }
        catch (ClientConfigException ex)
        {
            return NotSaved + ex.Message;
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            return NotSaved + ex.Message;
        }
        finally
        {
            TryDelete(temp);
        }
    }

    private static void TryDelete(string path)
    {
        try
        {
            System.IO.File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            // A leftover temp file is overwritten by the next save.
        }
    }
}
