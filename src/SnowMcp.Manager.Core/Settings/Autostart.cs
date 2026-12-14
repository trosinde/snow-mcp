namespace SnowMcp.Manager.Core.Settings;

/// <summary>The per-user Run key (<c>HKCU\Software\Microsoft\Windows\CurrentVersion\Run</c>), abstracted for tests.</summary>
public interface IRunKey
{
    string? ReadValue(string name);

    void WriteValue(string name, string value);

    void DeleteValue(string name);
}

/// <summary>"Start with Windows" (spec manager-shell): one value in the user's Run key, no admin rights.</summary>
public sealed class AutostartService(IRunKey runKey, string managerExePath)
{
    public const string ValueName = "SnowMcpManager";

    public const string MinimizedArgument = "--minimized";

    public string Command => $"\"{managerExePath}\" {MinimizedArgument}";

    public bool IsEnabled => runKey.ReadValue(ValueName) is { } v && v.Contains(managerExePath, StringComparison.OrdinalIgnoreCase);

    public void Set(bool enabled)
    {
        if (enabled)
        {
            runKey.WriteValue(ValueName, Command);
        }
        else
        {
            runKey.DeleteValue(ValueName);
        }
    }
}
