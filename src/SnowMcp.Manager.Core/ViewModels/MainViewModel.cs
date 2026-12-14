using SnowMcp.Manager.Core.Mvvm;

namespace SnowMcp.Manager.Core.ViewModels;

public sealed record NavItem(string Key, string Title, string Icon);

/// <summary>Main window (spec manager-shell): navigation and the current page.</summary>
public sealed class MainViewModel : ObservableObject
{
    private NavItem _current;

    public MainViewModel(CatalogPageViewModel catalog)
    {
        Catalog = catalog;
        NavItems = [new NavItem("catalog", "Catalog & permissions", "shield")];
        _current = NavItems[0];
    }

    public static string Title => TrayText.WindowTitle;

    public IReadOnlyList<NavItem> NavItems { get; }

    public CatalogPageViewModel Catalog { get; }

    public NavItem Current
    {
        get => _current;
        set => Set(ref _current, value);
    }

    public object Page => Catalog;

    public static string FooterVersion => $"Version {SnowMcp.Core.ProductInfo.Version}";
}
