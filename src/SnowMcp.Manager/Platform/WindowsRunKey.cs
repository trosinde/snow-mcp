using Microsoft.Win32;
using SnowMcp.Manager.Core.Settings;

namespace SnowMcp.Manager.Platform;

/// <summary>The current user's Run key; no admin rights (spec manager-shell, "Start with Windows").</summary>
public sealed class WindowsRunKey : IRunKey
{
    private const string KeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";

    public string? ReadValue(string name)
    {
        using var key = Registry.CurrentUser.OpenSubKey(KeyPath);
        return key?.GetValue(name) as string;
    }

    public void WriteValue(string name, string value)
    {
        using var key = Registry.CurrentUser.CreateSubKey(KeyPath);
        key.SetValue(name, value);
    }

    public void DeleteValue(string name)
    {
        using var key = Registry.CurrentUser.OpenSubKey(KeyPath, writable: true);
        key?.DeleteValue(name, throwOnMissingValue: false);
    }

    /// <summary>The autostart of the Manager next to this program (installed: <c>%LOCALAPPDATA%\SnowMcp\current</c>).</summary>
    public static AutostartService Autostart() =>
        new(new WindowsRunKey(), Path.Combine(AppContext.BaseDirectory, SnowMcp.Core.ProductInfo.ManagerExe));
}
