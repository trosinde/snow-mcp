using SnowMcp.Manager.Platform;
using Velopack;

namespace SnowMcp.Manager;

public static class Program
{
    /// <summary>
    /// Velopack must run first: during install, update and uninstall it calls the exe with special arguments, runs
    /// its hooks and exits before any window appears (spec packaging). Installing turns "Start with Windows" on,
    /// uninstalling removes it (spec manager-shell).
    /// </summary>
    [STAThread]
    public static void Main(string[] args)
    {
        VelopackApp.Build()
            .OnAfterInstallFastCallback(_ => WindowsRunKey.Autostart().Set(true))
            .OnBeforeUninstallFastCallback(_ => WindowsRunKey.Autostart().Set(false))
            .SetArgs(args)
            .Run();

        var app = new App();
        app.InitializeComponent();
        app.Run();
    }
}
