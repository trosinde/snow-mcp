using SnowMcp.Manager.Core.Mvvm;

namespace SnowMcp.Manager.Core.ViewModels;

public sealed record NavItem(string Key, string Title, string Icon);

/// <summary>One page of the main window: its navigation entry and its view model.</summary>
public sealed record PageEntry(NavItem Item, object Page);

/// <summary>Main window (spec manager-shell): navigation and the current page.</summary>
public sealed class MainViewModel : ObservableObject
{
    public const string CatalogKey = "catalog";

    public const string LogKey = "log";

    public const string ClientsKey = "clients";

    private readonly IReadOnlyList<PageEntry> _pages;
    private NavItem _current;
    private bool _visible;

    public MainViewModel(CatalogPageViewModel catalog)
        : this(catalog, [CatalogPage(catalog)], CatalogKey)
    {
    }

    /// <summary>Main window with the given pages.</summary>
    /// <param name="catalog">The catalog page, also listed in <paramref name="pages"/>.</param>
    /// <param name="pages">Pages in navigation order.</param>
    /// <param name="startKey">Key of the page shown first.</param>
    public MainViewModel(CatalogPageViewModel catalog, IReadOnlyList<PageEntry> pages, string startKey)
    {
        ArgumentNullException.ThrowIfNull(pages);
        _pages = pages;
        NavItems = pages.Select(p => p.Item).ToList();
        Catalog = catalog;
        _current = NavItems.FirstOrDefault(n => n.Key == startKey) ?? NavItems[0];
    }

    public static string Title => TrayText.WindowTitle;

    public IReadOnlyList<NavItem> NavItems { get; }

    public CatalogPageViewModel Catalog { get; }

    /// <summary>Navigation entry of the catalog page.</summary>
    public static PageEntry CatalogPage(CatalogPageViewModel catalog) => new(new NavItem(CatalogKey, "Catalog & permissions", "shield"), catalog);

    /// <summary>Navigation entry of the page "Log" (spec log-page), after "Catalog &amp; permissions".</summary>
    public static PageEntry LogPage(LogPageViewModel log) => new(new NavItem(LogKey, LogPageViewModel.PageTitle, "list"), log);

    /// <summary>Navigation entry of the MCP clients page (last in the design order).</summary>
    public static PageEntry ClientsPage(ClientsViewModel clients) => new(new NavItem(ClientsKey, "MCP clients", "apps"), clients);

    public NavItem Current
    {
        get => _current;
        set
        {
            if (value is null || value == _current)
            {
                return;
            }

            // Leaving the catalog with unsaved rules asks first (spec catalog-permissions-page); false keeps the page.
            if (_current.Key == CatalogKey && CanLeaveCatalog is { } canLeave && !canLeave())
            {
                OnPropertyChanged();
                return;
            }

            var old = Page;
            if (Set(ref _current, value))
            {
                if (_visible)
                {
                    (old as IActivatablePage)?.Deactivate();
                    (Page as IActivatablePage)?.Activate();
                }

                OnPropertyChanged(nameof(Page));
            }
        }
    }

    /// <summary>Switches to the page with this key (tray menu, balloons); unknown keys are ignored.</summary>
    public void Navigate(string key)
    {
        if (NavItems.FirstOrDefault(n => n.Key == key) is { } item)
        {
            Current = item;
        }
    }

    /// <summary>Set by the window: resolves unsaved permission rules before the catalog page is left.</summary>
    public Func<bool>? CanLeaveCatalog { get; set; }

    /// <summary>The main window was shown or hidden; the current page starts or stops its work.</summary>
    public void SetWindowVisible(bool visible)
    {
        if (_visible == visible)
        {
            return;
        }

        _visible = visible;
        if (Page is IActivatablePage page)
        {
            if (visible)
            {
                page.Activate();
            }
            else
            {
                page.Deactivate();
            }
        }
    }

    public object Page => _pages.First(p => p.Item == Current).Page;

    /// <summary>The page view model with this key, or null.</summary>
    public object? PageFor(string key) => _pages.FirstOrDefault(p => p.Item.Key == key)?.Page;

    public static string FooterVersion => $"Version {SnowMcp.Core.ProductInfo.Version}";
}
