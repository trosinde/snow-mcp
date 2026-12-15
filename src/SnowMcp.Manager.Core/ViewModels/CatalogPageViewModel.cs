using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json.Nodes;
using SnowMcp.Core.Catalog;
using SnowMcp.Core.Permissions;
using SnowMcp.Core.Session;
using SnowMcp.Manager.Core.Mvvm;

namespace SnowMcp.Manager.Core.ViewModels;

/// <summary>
/// Page "Catalog &amp; permissions" (spec catalog-permissions-page, design D11): a flat row list that is loaded
/// through the session service step by step, a draft of the rules resolved live, and Save.
/// </summary>
public sealed class CatalogPageViewModel : ObservableObject
{
    public const string PageTitle = "Catalog & permissions";
    public const string LevelsLine = "Levels: catalog → category → item. The deepest level that is set applies.";
    public const string SearchPlaceholder = "Search in ServiceNow, e.g. visio, onboarding, license";
    public const string SavePrompt = "Save changes to the permissions?";
    public const string FilterAll = "All";
    public const string FilterOrderable = "Orderable only";
    public const string FilterOverrides = "Overrides only";
    public const string FilterHidden = "Hidden (Read blocked)";
    public const int PageSize = 50;

    private readonly Func<SnowSettings> _settings;
    private readonly CatalogClient _client;
    private readonly CatalogCache _cache;
    private readonly PermissionStore _store;
    private readonly TimeProvider _time;
    private readonly List<CatalogRow> _rows = [];
    private CatalogTree _tree = new();
    private PermissionSettings _draft = new();
    private string _filter = FilterAll;
    private string _searchText = "";
    private string? _searched;
    private readonly Dictionary<string, CatalogRow> _extra = new(StringComparer.Ordinal);
    private string? _error;
    private string _cacheFigures = "";
    private int _catalogCount;
    private int _categoryCount;
    private int _itemCount;
    private string _lastRefresh = "–";
    private bool _hasChanges;
    private bool _busy;
    private DateTimeOffset? _refreshed;

    public CatalogPageViewModel(Func<SnowSettings> settings, ISnowApi api, CatalogCache cache, PermissionStore store, TimeProvider? time = null)
    {
        _settings = settings;
        _client = new CatalogClient(api);
        _cache = cache;
        _store = store;
        _time = time ?? TimeProvider.System;
        RefreshCommand = new AsyncCommand(LoadAsync, () => !_busy && HasInstance, Fail);
        SaveCommand = new RelayCommand(Save, () => HasChanges);
        SearchCommand = new AsyncCommand(SearchAsync, () => !_busy && HasInstance && SearchText.Trim().Length >= 2, Fail);
        ClearSearchCommand = new RelayCommand(() =>
        {
            SearchText = "";
            ClearSearch();
        });
        ToggleCommand = new AsyncCommand(p => p is CatalogRow r ? ToggleAsync(r) : Task.CompletedTask, null, Fail);
        LoadMoreCommand = new AsyncCommand(p => p is CatalogRow r ? LoadMoreAsync(r) : Task.CompletedTask, null, Fail);
    }

    public static IReadOnlyList<string> Filters { get; } = [FilterAll, FilterOrderable, FilterOverrides, FilterHidden];

    public static IReadOnlyList<string> ToolChoices { get; } = [nameof(Access.Allowed), nameof(Access.Blocked)];

    public ObservableCollection<CatalogRow> Rows { get; } = [];

    public ObservableCollection<CatalogRow> SearchHits { get; } = [];

    /// <summary>True after a search: the table then shows only the hits instead of the tree.</summary>
    public bool IsSearching => _searched is not null;

    public string? SearchSummary => _searched is null
        ? null
        : string.Create(CultureInfo.InvariantCulture, $"{SearchHits.Count} results for «{_searched}» in ServiceNow – the table shows only these. Esc in the search field shows the whole catalog again.");

    public AsyncCommand RefreshCommand { get; }

    public RelayCommand SaveCommand { get; }

    public AsyncCommand SearchCommand { get; }

    public RelayCommand ClearSearchCommand { get; }

    public AsyncCommand ToggleCommand { get; }

    public AsyncCommand LoadMoreCommand { get; }

    public bool HasInstance => _settings().Instance is not null;

    public string? NoInstanceText => HasInstance ? null : SessionErrors.NoInstance;

    public string? Error
    {
        get => _error;
        private set => Set(ref _error, value);
    }

    public string CacheFigures
    {
        get => _cacheFigures;
        private set => Set(ref _cacheFigures, value);
    }

    /// <summary>Cached catalogs (figure on the Connection page).</summary>
    public int CatalogCount
    {
        get => _catalogCount;
        private set => Set(ref _catalogCount, value);
    }

    public int CategoryCount
    {
        get => _categoryCount;
        private set => Set(ref _categoryCount, value);
    }

    public int ItemCount
    {
        get => _itemCount;
        private set => Set(ref _itemCount, value);
    }

    /// <summary>Time of the last catalog load of this Manager as <c>HH:mm</c>, <c>–</c> before the first.</summary>
    public string LastRefresh
    {
        get => _lastRefresh;
        private set => Set(ref _lastRefresh, value);
    }

    /// <summary>Reads the figures from the cache again; MCP servers and searches add items in the meantime.</summary>
    public void ReloadFigures() => UpdateFigures();

    public bool HasChanges
    {
        get => _hasChanges;
        private set
        {
            if (Set(ref _hasChanges, value))
            {
                SaveCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string Filter
    {
        get => _filter;
        set
        {
            if (Set(ref _filter, value))
            {
                ApplyFilter();
            }
        }
    }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (Set(ref _searchText, value))
            {
                SearchCommand.RaiseCanExecuteChanged();
            }
        }
    }

    public string PeopleLookup
    {
        get => _draft.PeopleLookup.ToString();
        set
        {
            if (Enum.TryParse<Access>(value, out var a) && a != _draft.PeopleLookup)
            {
                _draft.PeopleLookup = a;
                HasChanges = true;
                OnPropertyChanged();
            }
        }
    }

    public string Approvals
    {
        get => _draft.Approvals.ToString();
        set
        {
            if (Enum.TryParse<Access>(value, out var a) && a != _draft.Approvals)
            {
                _draft.Approvals = a;
                HasChanges = true;
                OnPropertyChanged();
            }
        }
    }

    /// <summary>Reads the rules and the cache and loads catalogs with their top-level categories.</summary>
    public async Task LoadAsync()
    {
        var load = _store.Load();
        _draft = load.Settings;
        _tree = CatalogTree.FromCache(_cache.Snapshot());
        Error = load.Damaged ? PermissionStore.DamagedText : null;
        HasChanges = false;
        OnPropertyChanged(nameof(PeopleLookup));
        OnPropertyChanged(nameof(Approvals));
        _rows.Clear();
        _extra.Clear();
        ClearSearch();
        var all = new CatalogRow(this, RowKind.AllCatalogs, "", "All catalogs", null) { Info = "default" };
        _rows.Add(all);
        if (!HasInstance)
        {
            OnPropertyChanged(nameof(NoInstanceText));
            Resolve();
            return;
        }

        await RunAsync(async () =>
        {
            var catalogs = await _client.CatalogsAsync(CancellationToken.None);
            var categories = new List<CategoryInfo>();
            foreach (var c in catalogs)
            {
                _tree.Add(c);
                var tops = await _client.TopCategoriesAsync(c.SysId, CancellationToken.None);
                categories.AddRange(tops);
                var catalogRow = new CatalogRow(this, RowKind.Catalog, c.SysId, c.Title ?? c.SysId, all)
                {
                    CatalogId = c.SysId,
                    Info = $"catalog · {tops.Count} categories",
                    IsExpanded = true,
                    Loaded = true,
                };
                _rows.Add(catalogRow);
                foreach (var t in tops)
                {
                    _tree.Add(t);
                    _rows.Add(CategoryRow(t, catalogRow));
                }
            }

            _cache.Store(CacheBatch.Of(catalogs: catalogs, categories: categories));
            _refreshed = _time.GetLocalNow();
        });
        Resolve();
    }

    /// <summary>Opens or closes a category; the first open loads its subcategories and 50 items.</summary>
    public async Task ToggleAsync(CatalogRow row)
    {
        ArgumentNullException.ThrowIfNull(row);
        if (!row.CanExpand)
        {
            return;
        }

        if (row.IsExpanded)
        {
            row.IsExpanded = false;
            ApplyFilter();
            return;
        }

        if (row.Kind == RowKind.Category && !row.Loaded)
        {
            await RunAsync(async () =>
            {
                var info = await _client.CategoryAsync(row.SysId, CancellationToken.None);
                info = info with { CatalogId = info.CatalogId ?? row.CatalogId };
                _tree.Add(info);
                var at = _rows.IndexOf(row) + 1;
                foreach (var sub in info.Subcategories)
                {
                    var subInfo = new CategoryInfo(sub.SysId, sub.Title, null, row.SysId, row.CatalogId, []);
                    _rows.Insert(at++, CategoryRow(subInfo, row));
                }

                row.Loaded = true;
                await LoadItemsAsync(row, at);
                _cache.Store(CacheBatch.Of(categories: [info]));
            });
        }

        row.IsExpanded = true;
        Resolve();
    }

    public async Task LoadMoreAsync(CatalogRow more)
    {
        ArgumentNullException.ThrowIfNull(more);
        var category = more.Parent!;
        var at = _rows.IndexOf(more);
        _rows.Remove(more);
        await RunAsync(() => LoadItemsAsync(category, at));
        Resolve();
    }

    /// <summary>Server-side search; hits are shown with their rules and go into the cache.</summary>
    public async Task SearchAsync()
    {
        var text = SearchText.Trim();
        await RunAsync(async () =>
        {
            var page = await _client.ItemsAsync(text, null, null, PageSize, 0, CancellationToken.None);
            _cache.Store(CacheBatch.Of(items: page.Items));
            SearchHits.Clear();
            foreach (var item in page.Items)
            {
                _tree.Add(item);
                SearchHits.Add(ItemRow(item, null));
            }

            _searched = text;
            OnPropertyChanged(nameof(IsSearching));
            OnPropertyChanged(nameof(SearchSummary));
        });
        Resolve();
    }

    private void ClearSearch()
    {
        SearchHits.Clear();
        _searched = null;
        OnPropertyChanged(nameof(IsSearching));
        OnPropertyChanged(nameof(SearchSummary));
        if (_rows.Count > 0)
        {
            ApplyFilter();
        }
    }

    /// <summary>Items with an own rule that the tree has not loaded yet, so "Overrides only" never misses one.</summary>
    private void AddOverriddenItems()
    {
        var cacheItems = _cache.Snapshot()?["items"] as JsonObject;
        var inTree = _rows.Where(r => r.Kind == RowKind.Item).Select(r => r.SysId).ToHashSet(StringComparer.Ordinal);
        foreach (var id in _draft.Items.Keys.Where(id => !inTree.Contains(id) && !_extra.ContainsKey(id)))
        {
            var name = cacheItems?[id]?["name"]?.GetValue<string>();
            _extra[id] = ItemRow(new ItemSummary(id, name, null, [], [], null), null);
        }
    }

    public void Save()
    {
        _store.Save(_draft);
        HasChanges = false;
    }

    internal void OnRuleChanged(CatalogRow row)
    {
        _draft.Set(row.Level, row.SysId, PermissionSettings.Normalise(row.Level, row.Rule));
        HasChanges = true;
        // The same item can be in the tree and in the search hits.
        Resolve();
    }

    private async Task LoadItemsAsync(CatalogRow category, int at)
    {
        var page = await _client.ItemsAsync(null, null, category.SysId, PageSize, category.LoadedItems, CancellationToken.None);
        var items = page.Items
            .Select(i => i.Categories.Any(c => c.SysId == category.SysId) ? i : i with { Categories = [.. i.Categories, new Ref(category.SysId, category.Title)] })
            .ToList();
        foreach (var item in items)
        {
            _tree.Add(item);
            _rows.Insert(at++, ItemRow(item, category));
        }

        category.LoadedItems += items.Count;
        _cache.Store(CacheBatch.Of(items: items));
        if (page.More)
        {
            var left = category.ItemCount is { } total && total > category.LoadedItems ? total - category.LoadedItems : (int?)null;
            var text = left is { } n ? string.Create(CultureInfo.InvariantCulture, $"Load 50 more · {n} not loaded") : "Load 50 more";
            _rows.Insert(at, new CatalogRow(this, RowKind.LoadMore, category.SysId, text, category));
        }
    }

    private CatalogRow CategoryRow(CategoryInfo info, CatalogRow parent) =>
        new(this, RowKind.Category, info.SysId, info.Title ?? info.SysId, parent)
        {
            Url = SnowLinks.Category(_settings(), info.SysId),
            CatalogId = info.CatalogId ?? parent.CatalogId,
            ItemCount = info.ItemCount,
            Info = info.ItemCount is { } n ? string.Create(CultureInfo.InvariantCulture, $"category · {n} items") : "category · not loaded",
        };

    private CatalogRow ItemRow(ItemSummary item, CatalogRow? parent) =>
        new(this, RowKind.Item, item.SysId, item.Name ?? item.SysId, parent)
        {
            Url = SnowLinks.Item(_settings(), item.SysId),
            CatalogId = parent?.CatalogId,
        };

    /// <summary>Resolves every row against the draft and refreshes the view.</summary>
    private void Resolve()
    {
        AddOverriddenItems();
        var resolver = new PermissionResolver(_draft, _tree);
        foreach (var row in _rows.Concat(SearchHits).Concat(_extra.Values))
        {
            var effective = row.Kind switch
            {
                RowKind.Catalog => resolver.Catalog(row.SysId),
                RowKind.Category => resolver.Category(row.SysId, row.CatalogId),
                RowKind.Item => resolver.Item(row.SysId),
                RowKind.LoadMore => row.Effective,
                _ => new Effective(Access.Allowed, Reasons.Default, Access.Blocked, Reasons.Default),
            };
            row.Show(row.IsEditable ? _draft.Get(row.Level, row.SysId) : LevelRule.None, effective);
        }

        UpdateFigures();
        ApplyFilter();
    }

    private void ApplyFilter()
    {
        bool Match(CatalogRow r) => _filter switch
        {
            FilterOrderable => r.Kind == RowKind.Item && r.Effective.Order != Access.Blocked,
            FilterOverrides => r.HasOverride,
            FilterHidden => r.IsEditable && r.Effective.Read == Access.Blocked,
            _ => true,
        };

        if (IsSearching)
        {
            Rows.Clear();
            foreach (var hit in SearchHits.Where(Match))
            {
                Rows.Add(hit);
            }

            return;
        }

        var keep = new HashSet<CatalogRow>();
        foreach (var r in _rows.Where(r => _filter == FilterAll ? Visible(r) : Match(r)))
        {
            // A match keeps its parents, so the tree stays readable.
            for (var p = r; p is not null; p = p.Parent)
            {
                keep.Add(p);
            }
        }

        Rows.Clear();
        foreach (var r in _rows.Where(keep.Contains))
        {
            Rows.Add(r);
        }

        if (_filter != FilterAll)
        {
            foreach (var r in _extra.Values.Where(Match))
            {
                Rows.Add(r);
            }
        }
    }

    /// <summary>In "All": a row is shown when every parent is open.</summary>
    private static bool Visible(CatalogRow row)
    {
        for (var p = row.Parent; p is not null; p = p.Parent)
        {
            if (p.Kind != RowKind.AllCatalogs && !p.IsExpanded)
            {
                return false;
            }
        }

        return true;
    }

    private void UpdateFigures()
    {
        var cache = _cache.Snapshot();
        int Count(string key) => cache?[key] is JsonObject o ? o.Count : 0;
        CatalogCount = Count("catalogs");
        CategoryCount = Count("categories");
        ItemCount = Count("items");
        LastRefresh = _refreshed is { } r ? r.ToString("HH:mm", CultureInfo.InvariantCulture) : "–";
        CacheFigures = string.Create(CultureInfo.InvariantCulture,
            $"Cache: {CatalogCount} catalogs · {CategoryCount} categories · {ItemCount} items loaded · refreshed {LastRefresh}");
    }

    private async Task RunAsync(Func<Task> work)
    {
        _busy = true;
        RefreshCommand.RaiseCanExecuteChanged();
        SearchCommand.RaiseCanExecuteChanged();
        try
        {
            Error = null;
            await work();
        }
        catch (SessionException ex)
        {
            Error = ex.Message;
        }
        finally
        {
            _busy = false;
            RefreshCommand.RaiseCanExecuteChanged();
            SearchCommand.RaiseCanExecuteChanged();
        }
    }

    private void Fail(Exception ex) => Error = ex.Message;
}
