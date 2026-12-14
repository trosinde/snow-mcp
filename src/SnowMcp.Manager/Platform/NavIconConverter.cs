using System.Globalization;
using System.Windows.Data;

namespace SnowMcp.Manager.Platform;

/// <summary>Icon name of a navigation entry → Segoe Fluent Icons glyph.</summary>
public sealed class NavIconConverter : IValueConverter
{
    public object Convert(object value, Type targetType, object parameter, CultureInfo culture) => (value as string) switch
    {
        "plug" => "",
        "list" => "",
        "apps" => "",
        _ => "",
    };

    public object ConvertBack(object value, Type targetType, object parameter, CultureInfo culture) => throw new NotSupportedException();
}
