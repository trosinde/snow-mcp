using System.ComponentModel;
using System.Windows.Controls;
using System.Windows.Threading;
using SnowMcp.Manager.Core.ViewModels;

namespace SnowMcp.Manager.Views;

/// <summary>
/// Page "Log" (spec log-page, design D4): polls the log once a second while the view model is active (page current
/// in the visible main window); inactive, nothing is read.
/// </summary>
public partial class LogView : UserControl
{
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromSeconds(1) };
    private LogPageViewModel? _vm;

    public LogView()
    {
        InitializeComponent();
        _timer.Tick += (_, _) => _vm?.Poll();
        DataContextChanged += (_, _) => Attach(DataContext as LogPageViewModel);
        Unloaded += (_, _) => _timer.Stop();
        Loaded += (_, _) => Sync();
    }

    private void Attach(LogPageViewModel? vm)
    {
        if (_vm is not null)
        {
            _vm.PropertyChanged -= OnChanged;
        }

        _vm = vm;
        if (_vm is not null)
        {
            _vm.PropertyChanged += OnChanged;
        }

        Sync();
    }

    private void OnChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(LogPageViewModel.IsActive))
        {
            Sync();
        }
    }

    private void Sync()
    {
        if (_vm is { IsActive: true } && IsLoaded)
        {
            _timer.Start();
        }
        else
        {
            _timer.Stop();
        }
    }
}
