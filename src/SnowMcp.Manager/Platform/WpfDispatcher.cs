using System.Windows.Threading;
using SnowMcp.Manager.Core.Mvvm;

namespace SnowMcp.Manager.Platform;

/// <summary><see cref="IUiDispatcher"/> on the WPF dispatcher of the app.</summary>
public sealed class WpfDispatcher(Dispatcher dispatcher) : IUiDispatcher
{
    public void Post(Action action) => dispatcher.BeginInvoke(action);
}
