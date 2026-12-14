using System.Windows;
using System.Windows.Controls;
using SnowMcp.Manager.Platform;

namespace SnowMcp.Manager.Views;

public partial class CatalogPermissionsView : UserControl
{
    public CatalogPermissionsView()
    {
        InitializeComponent();
    }

    private void OpenLink(object sender, RoutedEventArgs e) => Browser.Open((sender as FrameworkElement)?.Tag as string);
}
