using System.Globalization;
using System.Windows;
using System.Windows.Data;
using System.Windows.Media;

namespace SnowMcp.Manager.Platform;

/// <summary>true → Collapsed.</summary>
public sealed class InverseBoolToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is true ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>null or empty text → Collapsed.</summary>
public sealed class NullToVisibilityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) =>
        value is null || (value is string s && s.Length == 0) ? Visibility.Collapsed : Visibility.Visible;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Tree depth → left margin of 22 px per level.</summary>
public sealed class IndentConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => new Thickness((value is int d ? d : 0) * 22.0, 0, 0, 0);

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>Inherited value → faded (0.5).</summary>
public sealed class InheritedOpacityConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => value is true ? 0.5 : 1.0;

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}

/// <summary>"Allowed" / "Ask" / "Blocked" → pill background (parameter "fg": foreground), colours of the design canvas.</summary>
public sealed class AccessBrushConverter : IValueConverter
{
    private static readonly Brush OkBg = Freeze("#E7F6EE");
    private static readonly Brush OkFg = Freeze("#0E5C30");
    private static readonly Brush AskBg = Freeze("#FFF4CC");
    private static readonly Brush AskFg = Freeze("#5C4300");
    private static readonly Brush BlkBg = Freeze("#FDE8E6");
    private static readonly Brush BlkFg = Freeze("#8A1A12");

    public object Convert(object value, Type targetType, object parameter, CultureInfo culture)
    {
        var fg = parameter as string == "fg";
        return (value as string) switch
        {
            "Allowed" => fg ? OkFg : OkBg,
            "Ask" => fg ? AskFg : AskBg,
            _ => fg ? BlkFg : BlkBg,
        };
    }

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();

    private static SolidColorBrush Freeze(string hex)
    {
        var b = new SolidColorBrush((Color)ColorConverter.ConvertFromString(hex));
        b.Freeze();
        return b;
    }
}

/// <summary>Opens a ServiceNow link in the default browser.</summary>
public static class Browser
{
    public static void Open(string? url)
    {
        if (Uri.TryCreate(url, UriKind.Absolute, out var uri) && uri.Scheme is "https" or "http")
        {
            using var _ = System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(uri.AbsoluteUri) { UseShellExecute = true });
        }
    }
}
