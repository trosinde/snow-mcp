using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using SnowMcp.Manager.Core.Approval;
using SnowMcp.Manager.Platform;
using SnowMcp.Manager.Tray;

namespace SnowMcp.Manager.Views;

/// <summary>
/// One approval window (spec order-approval). Order or Deny answers; closing or Esc denies; a cancel from the server or
/// the end of the countdown closes it without an answer.
/// </summary>
public partial class ApprovalWindow : Window
{
    private readonly ApprovalViewModel _vm;
    private readonly DispatcherTimer _timer;
    private bool _done;

    public ApprovalWindow(ApprovalViewModel vm)
    {
        ArgumentNullException.ThrowIfNull(vm);
        InitializeComponent();
        _vm = vm;
        DataContext = vm;
        Icon = TrayIcon.WindowIcon();
        _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(250) };
        _timer.Tick += (_, _) => Tick();
        Tick();
        _timer.Start();
    }

    /// <summary>The user's answer: true = Order, false = Deny.</summary>
    public event EventHandler<bool>? Answered;

    public string RequestId => _vm.Request.RequestId;

    /// <summary>Closes without an answer (cancelled by the server or expired).</summary>
    public void CloseQuietly()
    {
        _done = true;
        Close();
    }

    /// <summary>Brings the window back when it is minimized, hidden behind others or positioned off screen.</summary>
    public void Reveal()
    {
        if (_done)
        {
            return;
        }

        if (WindowState == WindowState.Minimized)
        {
            WindowState = WindowState.Normal;
        }

        Show();
        Topmost = false;
        Topmost = true;
        Activate();
        Focus();
    }

    private void Tick()
    {
        Countdown.Text = _vm.Countdown;
        if (_vm.Expired)
        {
            CloseQuietly();
        }
    }

    private void Answer(bool approved)
    {
        if (_done)
        {
            return;
        }

        _done = true;
        Answered?.Invoke(this, approved);
        Close();
    }

    private void OnOrder(object sender, RoutedEventArgs e) => Answer(true);

    private void OnDeny(object sender, RoutedEventArgs e) => Answer(false);

    private void OnCloseCommand(object sender, ExecutedRoutedEventArgs e) => Answer(false);

    private void OpenItem(object sender, RoutedEventArgs e) => Browser.Open(_vm.ItemUrl);

    protected override void OnClosing(CancelEventArgs e)
    {
        if (!_done)
        {
            // The close button counts as Deny.
            _done = true;
            Answered?.Invoke(this, false);
        }

        _timer.Stop();
        base.OnClosing(e);
    }
}
