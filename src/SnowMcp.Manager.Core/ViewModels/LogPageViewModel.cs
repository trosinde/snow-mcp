using System.Collections.ObjectModel;
using System.Globalization;
using System.Text.Json.Nodes;
using SnowMcp.Core.Catalog;
using SnowMcp.Core.Session;
using SnowMcp.Core.Tools;
using SnowMcp.Manager.Core.Mvvm;
using SnowMcp.Manager.Core.Platform;

namespace SnowMcp.Manager.Core.ViewModels;

/// <summary>
/// Page "Log" (spec log-page, design D4–D7): the tool calls of the last 30 days, newest first, with filter, search,
/// call details with links, CSV export and live update. The main window calls <see cref="Activate"/> and
/// <see cref="Deactivate"/>; the view runs <see cref="Poll"/> once a second while <see cref="IsActive"/>. The view
/// model has no timer of its own.
/// </summary>
public sealed class LogPageViewModel : ObservableObject, IActivatablePage
{
    public const string PageTitle = "Log";
    public const string EmptyText = "No tool calls in the last 30 days.";
    public const string SearchPlaceholder = "Tool, client, REQ or sys_id";
    public const string NoSelectionText = "Select a call to see its details.";
    public const string PrivacyNote = "Cookies, tokens, search terms, form values and people are never logged. Retention: 30 days, local.";
    public const string FilterAll = "All results";
    public const string FilterOk = "OK";
    public const string FilterOrdered = "Ordered";
    public const string FilterAsked = "Asked";
    public const string FilterDenied = "Denied";
    public const string FilterTimedOut = "Timed out";
    public const string FilterBlocked = "Blocked";
    public const string FilterRefused = "Refused";
    public const string FilterError = "Error";

    private readonly ToolCallLogReader _reader;
    private readonly Func<SnowSettings> _settings;
    private readonly Func<JsonObject?> _catalog;
    private readonly IDialogs _dialogs;
    private readonly TimeProvider _time;
    private readonly TimeZoneInfo _zone;
    private readonly List<ToolCallRecord> _all = [];
    private string _filter = FilterAll;
    private string _searchText = "";
    private LogRow? _selected;
    private string? _status;
    private bool _active;
    private string? _itemText;
    private string? _itemUrl;
    private string? _requestText;
    private string? _requestUrl;

    /// <summary>Page over the log folder; call <see cref="Activate"/> when it is shown.</summary>
    /// <param name="catalog">Snapshot of the local catalog cache, for item names.</param>
    public LogPageViewModel(ToolCallLogReader reader, Func<SnowSettings> settings, Func<JsonObject?> catalog, IDialogs dialogs, TimeProvider? time = null, TimeZoneInfo? zone = null)
    {
        _reader = reader;
        _settings = settings;
        _catalog = catalog;
        _dialogs = dialogs;
        _time = time ?? TimeProvider.System;
        _zone = zone ?? TimeZoneInfo.Local;
        ExportCommand = new RelayCommand(Export);
        OpenItemCommand = new RelayCommand(() => Open(ItemUrl));
        OpenRequestCommand = new RelayCommand(() => Open(RequestUrl));
    }

    public static IReadOnlyList<string> Filters { get; } =
        [FilterAll, FilterOk, FilterOrdered, FilterAsked, FilterDenied, FilterTimedOut, FilterBlocked, FilterRefused, FilterError];

    /// <summary>The rows shown (filter and search applied), newest first.</summary>
    public ObservableCollection<LogRow> Rows { get; } = [];

    public RelayCommand ExportCommand { get; }

    public RelayCommand OpenItemCommand { get; }

    public RelayCommand OpenRequestCommand { get; }

    /// <summary>True when there is no call at all in the last 30 days.</summary>
    public bool IsEmpty => _all.Count == 0;

    public string Filter
    {
        get => _filter;
        set
        {
            if (Set(ref _filter, Filters.Contains(value) ? value : FilterAll))
            {
                Apply();
            }
        }
    }

    public string SearchText
    {
        get => _searchText;
        set
        {
            if (Set(ref _searchText, value ?? ""))
            {
                Apply();
            }
        }
    }

    public LogRow? Selected
    {
        get => _selected;
        set
        {
            if (Set(ref _selected, value))
            {
                OnPropertyChanged(nameof(HasSelection));
                Describe();
            }
        }
    }

    public bool HasSelection => _selected is not null;

    /// <summary>Item of the selected call: name from the catalog cache, else its <c>sys_id</c>.</summary>
    public string? ItemText
    {
        get => _itemText;
        private set => Set(ref _itemText, value);
    }

    /// <summary>Link of the item in ServiceNow, or null (no instance or no item).</summary>
    public string? ItemUrl
    {
        get => _itemUrl;
        private set => Set(ref _itemUrl, value);
    }

    /// <summary>Request of the selected call: REQ number, or the request <c>sys_id</c>.</summary>
    public string? RequestText
    {
        get => _requestText;
        private set => Set(ref _requestText, value);
    }

    public string? RequestUrl
    {
        get => _requestUrl;
        private set => Set(ref _requestUrl, value);
    }

    /// <summary>Result line of the last export, e.g. <c>3 entries exported.</c></summary>
    public string? Status
    {
        get => _status;
        private set => Set(ref _status, value);
    }

    /// <summary>True while the page is shown in the visible main window; only then is the log read.</summary>
    public bool IsActive
    {
        get => _active;
        private set => Set(ref _active, value);
    }

    /// <summary>The page was left or the window hidden: stop reading the log.</summary>
    public void Deactivate() => IsActive = false;

    /// <summary>Full reload when the page is shown; drops records older than 30 days.</summary>
    public void Activate()
    {
        IsActive = true;
        var keep = _selected?.Record;
        _all.Clear();
        _all.AddRange(_reader.ReadAll());
        OnPropertyChanged(nameof(IsEmpty));
        Apply(keep);
    }

    /// <summary>Adds calls logged since the last read on top; filter, search and selection stay.</summary>
    public void Poll()
    {
        var added = _reader.ReadNew();
        if (added.Count == 0)
        {
            return;
        }

        _all.AddRange(added);
        OnPropertyChanged(nameof(IsEmpty));
        foreach (var record in added.Where(Matches))
        {
            var row = new LogRow(record, _zone);
            var index = 0;
            while (index < Rows.Count && Rows[index].Record.Time > record.Time)
            {
                index++;
            }

            Rows.Insert(index, row);
        }
    }

    private void Apply(ToolCallRecord? keep = null)
    {
        keep ??= _selected?.Record;
        Rows.Clear();
        LogRow? selected = null;
        foreach (var record in _all.Where(Matches).OrderByDescending(r => r.Time))
        {
            var row = new LogRow(record, _zone);
            Rows.Add(row);
            if (selected is null && record.Equals(keep))
            {
                selected = row;
            }
        }

        Selected = selected;
    }

    private bool Matches(ToolCallRecord r)
    {
        var result = _filter switch
        {
            FilterOk => r.Result == ToolResult.Ok,
            FilterOrdered => r.Result == ToolResult.Ordered,
            FilterAsked => r.Asked,
            FilterDenied => r.Result == ToolResult.Denied,
            FilterTimedOut => r.Result == ToolResult.TimedOut,
            FilterBlocked => r.Result == ToolResult.Blocked,
            FilterRefused => r.Result == ToolResult.Refused,
            FilterError => r.Result == ToolResult.Error,
            _ => true,
        };
        var text = _searchText.Trim();
        return result && (text.Length == 0
            || new[] { r.Tool, r.Client, r.Request, r.SysId, r.RequestSysId }.Any(v => v?.Contains(text, StringComparison.OrdinalIgnoreCase) == true));
    }

    /// <summary>Item and request of the selected call with their links (design D6).</summary>
    private void Describe()
    {
        string? item = null, itemUrl = null, request = null, requestUrl = null;
        if (_selected?.Record is { } r)
        {
            var settings = _settings();
            if (r.SysId is { } id && r.Tool == "snow_get_request")
            {
                request = id;
                requestUrl = SnowLinks.Request(settings, id);
            }
            else if (r.SysId is { } itemId)
            {
                item = ItemName(itemId) ?? itemId;
                itemUrl = SnowLinks.Item(settings, itemId);
            }

            if (r.Request is { } number)
            {
                request = number;
                requestUrl = r.RequestSysId is { } requestId ? SnowLinks.Request(settings, requestId) : null;
            }
        }

        ItemText = item;
        ItemUrl = itemUrl;
        RequestText = request;
        RequestUrl = requestUrl;
    }

    private string? ItemName(string sysId) =>
        _catalog()?["items"]?[sysId]?["name"] is JsonValue v && v.TryGetValue<string>(out var name) && name.Length > 0 ? name : null;

    private void Open(string? url)
    {
        if (url is not null)
        {
            _dialogs.OpenUrl(url);
        }
    }

    private void Export()
    {
        Status = null;
        var name = string.Create(CultureInfo.InvariantCulture, $"snow-mcp-log-{TimeZoneInfo.ConvertTime(_time.GetUtcNow(), _zone):yyyyMMdd}.csv");
        var path = _dialogs.SaveFile("Export log", name, "CSV files (*.csv)|*.csv");
        if (path is null)
        {
            return;
        }

        var records = Rows.Select(r => r.Record).Reverse().ToList();
        try
        {
            ToolCallCsv.Write(records, path, _zone);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            _dialogs.ShowError("Export log", $"The log could not be exported: {ex.Message}");
            return;
        }

        Status = string.Create(CultureInfo.InvariantCulture, $"{records.Count} entries exported.");
    }
}
