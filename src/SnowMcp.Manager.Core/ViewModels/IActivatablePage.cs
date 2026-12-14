namespace SnowMcp.Manager.Core.ViewModels;

/// <summary>A page that works only while it is shown (for example polling); the main window tells it.</summary>
public interface IActivatablePage
{
    /// <summary>The page became current in the visible main window.</summary>
    void Activate();

    /// <summary>The page was left or the main window was hidden.</summary>
    void Deactivate();
}
