using Velopack;

namespace SnowMcp.Manager;

public static class Program
{
    /// <summary>
    /// Velopack must run first: during install, update and uninstall it calls the exe with special arguments, runs
    /// its hooks and exits before any window appears (spec packaging).
    /// </summary>
    [STAThread]
    public static void Main(string[] args)
    {
        VelopackApp.Build().SetArgs(args).Run();

        var app = new App();
        app.InitializeComponent();
        app.Run();
    }
}
