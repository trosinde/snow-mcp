using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using SnowMcp.Core.Session;
using SnowMcp.Core.Tools;
using SnowMcp.Manager;
using SnowMcp.Manager.Core.Approval;
using SnowMcp.Manager.Core.Updates;
using SnowMcp.Manager.Core.ViewModels;
using SnowMcp.Manager.Platform;
using SnowMcp.Manager.Views;

namespace SnowMcp.Screenshots;

/// <summary>
/// Renders the real Manager views with placeholder data (see <see cref="Fixture"/>) to PNG files:
/// docs/manual/images/*.png for the manual and docs/assets/*.png for the README.
/// Usage: Screenshots.exe [repository root]. Exit code 1 when a view fails to render.
/// </summary>
public static class Program
{
    /// <summary>Pixels per DIP: 2 gives sharp images on high-density screens; the docs show them at half size.</summary>
    private const double Scale = 2.0;

    private const int Width = 1344;
    private const int Height = 1000;

    [STAThread]
    public static int Main(string[] args)
    {
        var root = Path.GetFullPath(args.Length > 0 ? args[0] : ".");
        var manual = Path.Combine(root, "docs", "manual", "images");
        var assets = Path.Combine(root, "docs", "assets");
        if (!Directory.Exists(manual) || !Directory.Exists(assets))
        {
            Console.Error.WriteLine($"docs/manual/images or docs/assets not found below {root}.");
            return 2;
        }

        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown, ThemeMode = ThemeMode.Light };
        app.Resources.MergedDictionaries.Add(new ResourceDictionary
        {
            Source = new Uri("pack://application:,,,/SnowMcp.Manager;component/Themes/Theme.xaml", UriKind.Absolute),
        });

        var exit = 0;
        app.Startup += async (_, _) =>
        {
            try
            {
                await RunAsync(manual, assets);
            }
            catch (Exception ex)
            {
                Console.Error.WriteLine(ex);
                exit = 1;
            }
            finally
            {
                app.Shutdown(exit);
            }
        };
        app.Run();
        return exit;
    }

    private static async Task RunAsync(string manual, string assets)
    {
        using var fx = Fixture.Create();
        var dispatcher = Dispatcher.CurrentDispatcher;

        // 1. A fresh Manager: no instance yet, no service running.
        var fresh = fx.Manager(dispatcher, configured: false, out _, out _, out _);
        using (var shell = Shell.Create(fresh))
        {
            fresh.SetWindowVisible(true);
            await shell.PageAsync("connection", fx, Path.Combine(manual, "connection-not-configured.png"));
            fresh.SetWindowVisible(false);
        }

        // 2. Connected to snow.example.local and signed in, two MCP servers connected to the session service.
        fx.Snow.Status = new SessionStatus("Running", 2, Fixture.Host);
        var vm = fx.Manager(dispatcher, configured: true, out var connection, out var log, out _);
        using var main = Shell.Create(vm);
        vm.SetWindowVisible(true);

        await vm.Catalog.LoadAsync();
        await Expand(vm.Catalog, "Software");
        await Expand(vm.Catalog, "Office");
        Check(vm.Catalog.Error is null, $"catalog: {vm.Catalog.Error}");

        await main.PageAsync("connection", fx, Path.Combine(manual, "connection.png"), Path.Combine(assets, "feature-connection.png"), prepare: async () =>
        {
            await connection.TestCommand.ExecuteAsync();
            await connection.PollAsync();
            Check(connection.User.StartsWith("Max Muster", StringComparison.Ordinal), $"user: {connection.User}");
        });

        await main.PageAsync("catalog", fx, Path.Combine(manual, "catalog.png"));

        await main.PageAsync("catalog", fx, Path.Combine(manual, "catalog-search.png"), prepare: async () =>
        {
            vm.Catalog.SearchText = "visio";
            await vm.Catalog.SearchCommand.ExecuteAsync();
            Check(vm.Catalog.SearchHits.Count > 0, "search hits");
        });
        vm.Catalog.ClearSearchCommand.Execute(null);

        await main.PageAsync("log", fx, Path.Combine(manual, "log.png"), Path.Combine(assets, "feature-log.png"), prepare: () =>
        {
            log.Selected = log.Rows.FirstOrDefault(r => r.Record.Result == ToolResult.Ordered);
            Check(log.Selected is not null, "ordered call in the log");
            return Task.CompletedTask;
        }, width: 1600);

        await main.PageAsync("clients", fx, Path.Combine(manual, "clients.png"), Path.Combine(assets, "feature-clients.png"));

        // The approval window alone, and in front of the catalog page for the README.
        var approval = new ApprovalWindow(new ApprovalViewModel(Fixture.Approval(), TimeProvider.System))
        {
            ShowActivated = false,
            ShowInTaskbar = false,
            Topmost = false,
            Left = -20000,
            Top = -20000,
        };
        approval.Show();
        await SettleAsync();
        var toast = (FrameworkElement)approval.Content;
        Save(Render(toast, null), Path.Combine(manual, "approval.png"));

        vm.Current = vm.NavItems.First(n => n.Key == MainViewModel.CatalogKey);
        await SettleAsync();
        var page = main.Host;
        Save(Render(page, (toast, new Point(page.ActualWidth - toast.ActualWidth - 24, page.ActualHeight - toast.ActualHeight - 24))),
            Path.Combine(assets, "hero.png"));

        approval.CloseQuietly();
        vm.SetWindowVisible(false);
    }

    private static async Task Expand(CatalogPageViewModel page, string title)
    {
        var row = page.Rows.FirstOrDefault(r => r.Title == title) ?? throw new InvalidOperationException($"Row {title} not found.");
        await page.ToggleAsync(row);
    }

    private static void Check(bool condition, string what)
    {
        if (!condition)
        {
            throw new InvalidOperationException($"Screenshot fixture: {what}.");
        }
    }

    /// <summary>The real main window's content in a borderless off-screen host of a fixed size.</summary>
    private sealed class Shell : IDisposable
    {
        private readonly MainWindow _window;
        private readonly HwndSource _source;
        private readonly MainViewModel _vm;

        private Shell(MainViewModel vm, MainWindow window, Border host, HwndSource source)
        {
            _vm = vm;
            _window = window;
            Host = host;
            _source = source;
        }

        public Border Host { get; }

        public static Shell Create(MainViewModel vm)
        {
            // The runner's screen is small and Windows shrinks a normal window to the screen, so the views are moved
            // from the real MainWindow into a host of a fixed size.
            var window = new MainWindow { DataContext = vm, AllowClose = true };

            // Footer as in an installed Manager with an update source and no newer version.
            if (window.FindName("Footer") is FrameworkElement footer)
            {
                footer.DataContext = new FooterViewModel(new UpdateService(new NoUpdate(), isInstalled: true), new SilentDialogs(),
                    new WpfDispatcher(window.Dispatcher));
            }

            var content = (FrameworkElement)window.Content;
            window.Content = null;
            var host = new Border
            {
                Child = content,
                Width = Width,
                Height = Height,
                DataContext = vm,
                Background = window.Background,
                UseLayoutRounding = true,
            };
            TextOptions.SetTextFormattingMode(host, TextFormattingMode.Display);
            TextElement.SetFontFamily(host, window.FontFamily);
            TextElement.SetForeground(host, window.Foreground);
            foreach (var key in window.Resources.Keys)
            {
                host.Resources[key] = window.Resources[key];
            }

            var source = new HwndSource(new HwndSourceParameters("Snow MCP screenshots", Width, Height)
            {
                PositionX = -20000,
                PositionY = -20000,
                WindowStyle = unchecked((int)0x90000000), // WS_POPUP | WS_VISIBLE
                ExtendedWindowStyle = 0x00000080, // WS_EX_TOOLWINDOW: not in the taskbar
            })
            {
                RootVisual = host,
                SizeToContent = SizeToContent.WidthAndHeight,
            };
            return new Shell(vm, window, host, source);
        }

        public async Task PageAsync(string key, Fixture fx, string file, string? second = null, Func<Task>? prepare = null, int width = Width)
        {
            Host.Width = width;
            _vm.Current = _vm.NavItems.First(n => n.Key == key);
            await SettleAsync();
            if (prepare is not null)
            {
                await prepare();
            }

            await SettleAsync();
            HidePaths(Host, fx.Profile);
            var png = Render(Host, null);
            Save(png, file);
            if (second is not null)
            {
                Save(png, second);
            }
        }

        public void Dispose()
        {
            _source.Dispose();
            _window.Close();
        }
    }

    /// <summary>An update source without a newer version.</summary>
    private sealed class NoUpdate : IUpdateBackend
    {
        public Task<string?> CheckAsync(CancellationToken ct) => Task.FromResult<string?>(null);

        public Task ApplyAsync(Action<int>? progress, CancellationToken ct) => Task.CompletedTask;
    }

    /// <summary>
    /// Replaces the temporary profile folder (e.g. C:\Users\runneradmin\AppData\Local\Temp\...) in every text with
    /// the placeholder <see cref="Fixture.DisplayProfile"/>, plain and JSON-escaped.
    /// </summary>
    private static void HidePaths(DependencyObject root, string profile)
    {
        var pairs = new[]
        {
            (profile, Fixture.DisplayProfile),
            (profile.Replace(@"\", @"\\", StringComparison.Ordinal), Fixture.DisplayProfile.Replace(@"\", @"\\", StringComparison.Ordinal)),
        };

        string Fix(string text) => pairs.Aggregate(text, (t, p) => t.Replace(p.Item1, p.Item2, StringComparison.OrdinalIgnoreCase));

        void Walk(DependencyObject node)
        {
            if (node is TextBox box && Fix(box.Text) is var boxText && boxText != box.Text)
            {
                box.Text = boxText;
            }
            else if (node is TextBlock block && Fix(block.Text) is var blockText && blockText != block.Text)
            {
                block.Text = blockText;
            }

            for (var i = 0; i < VisualTreeHelper.GetChildrenCount(node); i++)
            {
                Walk(VisualTreeHelper.GetChild(node, i));
            }
        }

        Walk(root);
        if (root is UIElement element)
        {
            element.UpdateLayout();
        }
    }

    /// <summary>Lets bindings, async commands and layout finish.</summary>
    private static async Task SettleAsync()
    {
        for (var i = 0; i < 8; i++)
        {
            await Dispatcher.Yield(DispatcherPriority.ApplicationIdle);
            await Task.Delay(60);
        }
    }

    private static RenderTargetBitmap Render(FrameworkElement element, (FrameworkElement Visual, Point At)? overlay)
    {
        element.UpdateLayout();
        var size = new Size(element.ActualWidth, element.ActualHeight);
        var visual = new DrawingVisual();
        using (var dc = visual.RenderOpen())
        {
            dc.DrawRectangle(Background(element), null, new Rect(size));
            dc.DrawRectangle(new VisualBrush(element), null, new Rect(size));
            if (overlay is { } o)
            {
                var r = new Rect(o.At, new Size(o.Visual.ActualWidth, o.Visual.ActualHeight));
                dc.DrawRectangle(new SolidColorBrush(Color.FromArgb(40, 0, 0, 0)), null, new Rect(r.X + 2, r.Y + 4, r.Width, r.Height));
                dc.DrawRectangle(Background(o.Visual), new Pen(new SolidColorBrush(Color.FromArgb(50, 0, 0, 0)), 1), r);
                dc.DrawRectangle(new VisualBrush(o.Visual), null, r);
            }
        }

        return Bitmap(visual, size);
    }

    private static Brush Background(FrameworkElement element) =>
        (element as Control)?.Background ?? (element as Panel)?.Background ?? (element as Border)?.Background
        ?? Window.GetWindow(element)?.Background ?? Brushes.White;

    private static RenderTargetBitmap Bitmap(Visual visual, Size size)
    {
        var bmp = new RenderTargetBitmap((int)Math.Ceiling(size.Width * Scale), (int)Math.Ceiling(size.Height * Scale), 96 * Scale, 96 * Scale, PixelFormats.Pbgra32);
        bmp.Render(visual);
        bmp.Freeze();
        return bmp;
    }

    private static void Save(RenderTargetBitmap png, string path)
    {
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(png));
        using var file = File.Create(path);
        encoder.Save(file);
        Console.WriteLine($"{path} ({png.PixelWidth}x{png.PixelHeight})");
    }
}
