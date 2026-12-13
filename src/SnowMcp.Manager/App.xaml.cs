using System.Windows;
using SnowMcp.Manager.Core;
using Forms = System.Windows.Forms;

namespace SnowMcp.Manager;

/// <summary>Empty tray app (change setup-repository): a tray icon with "Exit", no windows yet.</summary>
public partial class App : Application, IDisposable
{
    private Forms.NotifyIcon? _tray;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add(TrayText.Exit, null, (_, _) => Shutdown());
        _tray = new Forms.NotifyIcon
        {
            Icon = System.Drawing.SystemIcons.Application,
            Text = TrayText.Tooltip,
            ContextMenuStrip = menu,
            Visible = true,
        };
    }

    protected override void OnExit(ExitEventArgs e)
    {
        Dispose();
        base.OnExit(e);
    }

    public void Dispose()
    {
        if (_tray is not null)
        {
            _tray.Visible = false;
            _tray.ContextMenuStrip?.Dispose();
            _tray.Dispose();
            _tray = null;
        }
        GC.SuppressFinalize(this);
    }
}
