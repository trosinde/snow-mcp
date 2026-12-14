using System.Diagnostics;
using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using Microsoft.Win32;
using SnowMcp.Manager.Core.Platform;

namespace SnowMcp.Manager.Platform;

/// <summary>WPF implementation of <see cref="IDialogs"/> (copied from AzDO MCP).</summary>
public sealed class WpfDialogs : IDialogs
{
    private static Window? Owner => Application.Current?.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive && w.IsVisible);

    public bool Confirm(string title, string message) =>
        Show(message, title, MessageBoxButton.OKCancel, MessageBoxImage.Question) == MessageBoxResult.OK;


    public void Info(string title, string message) => Show(message, title, MessageBoxButton.OK, MessageBoxImage.Information);

    public void ShowError(string title, string message) => Show(message, title, MessageBoxButton.OK, MessageBoxImage.Warning);

    public string? SaveFile(string title, string defaultName, string filter)
    {
        var dlg = new SaveFileDialog { Title = title, FileName = defaultName, Filter = filter };
        return dlg.ShowDialog(Owner) == true ? dlg.FileName : null;
    }

    public string? PickFolder(string title)
    {
        var dlg = new OpenFolderDialog { Title = title };
        return dlg.ShowDialog(Owner) == true ? dlg.FolderName : null;
    }

    public void OpenUrl(string url) => Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });

    public void OpenFolder(string path)
    {
        System.IO.Directory.CreateDirectory(path);
        Process.Start(new ProcessStartInfo("explorer.exe") { ArgumentList = { path }, UseShellExecute = false });
    }

    public void CopyText(string text) => Clipboard.SetText(text);

    private static MessageBoxResult Show(string message, string title, MessageBoxButton buttons, MessageBoxImage image) =>
        Owner is { } o
            ? MessageBox.Show(o, message, title, buttons, image)
            : MessageBox.Show(message, title, buttons, image);
}

internal static class Tones
{
    public static Brush Brush(string key) => (Brush)Application.Current.Resources[key];
}

/// <summary>"g"/"y"/"r"/"n" → pill background.</summary>
public sealed class ToneBackgroundConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => (value as string) switch
    {
        "g" => Tones.Brush("OkBg"),
        "y" => Tones.Brush("WarnBg"),
        "r" => Tones.Brush("ErrBg"),
        _ => Tones.Brush("NeutralBg"),
    };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

public sealed class ToneForegroundConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => (value as string) switch
    {
        "g" => Tones.Brush("OkFg"),
        "y" => Tones.Brush("WarnFg"),
        "r" => Tones.Brush("ErrFg"),
        _ => Tones.Brush("NeutralFg"),
    };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Tone string or <see cref="StatusLevel"/> → dot colour.</summary>
public sealed class LevelDotConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value switch
    {
        "g" or StatusLevel.Ok => Tones.Brush("OkDot"),
        "y" or StatusLevel.Warning => Tones.Brush("WarnDot"),
        "r" or StatusLevel.Error => Tones.Brush("ErrDot"),
        _ => Tones.Brush("NeutralFg"),
    };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
