using System.ComponentModel;
using System.Windows;
using SnowMcp.Manager.Core.ViewModels;
using SnowMcp.Manager.Tray;
using SnowMcp.Manager.Views;

namespace SnowMcp.Manager;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        Icon = TrayIcon.WindowIcon();
        Glyph.Source = Icon;
        DataContextChanged += (_, _) =>
        {
            if (DataContext is MainViewModel vm)
            {
                vm.CanLeaveCatalog = () => UnsavedPrompt.Resolve(this, vm.Catalog);
            }
        };
    }

    /// <summary>Set by the app when "Exit" was chosen; otherwise closing only hides to the tray.</summary>
    public bool AllowClose { get; set; }

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!AllowClose)
        {
            e.Cancel = true;
            if (DataContext is MainViewModel { Catalog: var page } && !UnsavedPrompt.Resolve(this, page))
            {
                return;
            }

            Hide();
            (DataContext as MainViewModel)?.SetWindowVisible(false);
        }

        base.OnClosing(e);
    }

    public void ShowAndActivate()
    {
        if (!IsVisible)
        {
            Show();
        }

        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Activate();
        Topmost = true;
        Topmost = false;
        Focus();
    }
}
