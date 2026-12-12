namespace AxisKit.Core.Data;

/// <summary>
/// Immutable request issued by one table. Return this instance with the response. Page starts
/// at 1, Offset at 0, and SortColumn is -1 when Direction is None.
/// </summary>
public sealed class TableQuery : EventArgs
{
    internal TableQuery(long version, PageState pages, string search, int sortColumn, SortDirection direction)
    {
        Version = version;
        Page = pages.Current;
        PageSize = pages.PageSize;
        Offset = pages.Offset;
        Search = search.Trim();
        SortColumn = sortColumn;
        Direction = direction;
    }

    public long Version { get; }
    public int Page { get; }
    public int PageSize { get; }
    public int Offset { get; }
    public string Search { get; }
    public int SortColumn { get; }
    public SortDirection Direction { get; }
}

/// <summary>Optional loading and error state for a table with host-supplied pages.</summary>
public interface IRemoteTableState : ITableState
{
    bool IsLoading { get; }
    string? Error { get; }
    TableQuery? PendingQuery { get; }
    event EventHandler<TableQuery>? QueryRequested;
    void Refresh();
}

/// <summary>
/// Single-writer table with one outstanding query and no transport dependencies. Subscribe to
/// QueryRequested and call Refresh to start. Hosts perform filtering, sorting and paging.
/// </summary>
public sealed class RemoteTableState<T> : IRemoteTableState where T : notnull
{
    private string _search = "";
    private int _selected = -1;
    private long _version;
    private long? _publishingTotalFor;

    public RemoteTableState(IEnumerable<TableColumn<T>> columns, int pageSize = 10)
    {
        Columns = TableColumns.Validate(columns);
        Pages = new PageState(0, pageSize, managed: true);
        Pages.Changed += (_, _) =>
        {
            // Coalesce page adjustments during SetCount only for the response that owns it.
            // If an observer starts a newer query, its navigation must work immediately.
            if (_publishingTotalFor != _version)
                Refresh();
        };
    }

    public event EventHandler? Changed;
    public event EventHandler? SelectionChanged;
    public event EventHandler<TableQuery>? QueryRequested;
    public IReadOnlyList<TableColumn<T>> Columns { get; }
    IReadOnlyList<ITableColumn> ITableState.Columns => Columns;
    public IReadOnlyList<TableRow> Rows { get; private set; } = [];
    public PageState Pages { get; }
    public TableQuery? PendingQuery { get; private set; }
    public bool IsLoading => PendingQuery is not null;
    public string? Error { get; private set; }
    public int SortColumn { get; private set; } = -1;
    public SortDirection Direction { get; private set; }
    public bool HasSelection => _selected >= 0;
    public T? SelectedItem => HasSelection ? (T)Rows[_selected].Item : default;

    public int SelectedIndex
    {
        get => _selected;
        set
        {
            if (value < -1 || value >= Rows.Count)
                throw new ArgumentOutOfRangeException(nameof(value));
            if (value == _selected)
                return;
            _selected = value;
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public string Search
    {
        get => _search;
        set
        {
            value ??= "";
            if (value == _search)
                return;
            _search = value;
            FirstPage();
        }
    }

    public void ToggleSort(int column)
    {
        if (!TableColumns.CanSort(Columns, column))
            return;
        (SortColumn, Direction) = TableColumns.NextSort(SortColumn, Direction, column);
        FirstPage();
    }

    private void FirstPage()
    {
        var version = _version;
        Pages.Current = 1;
        // PageState may be unchanged, or its event deferred while applying a total.
        if (_version == version)
            Refresh();
    }

    /// <summary>Invalidate any earlier request and clear the old page and its selection.</summary>
    public void Refresh()
    {
        var query = new TableQuery(++_version, Pages, Search, SortColumn, Direction);
        PendingQuery = query;
        Error = null;
        Rows = [];
        SelectedIndex = -1;
        Changed?.Invoke(this, EventArgs.Empty);
        // An observer may have changed the query inside either notification.
        if (PendingQuery == query)
            QueryRequested?.Invoke(this, query);
    }

    /// <summary>
    /// Apply a page and the count of all matching records. Stale, foreign or repeated
    /// completions return false without enumerating the supplied items.
    /// </summary>
    public bool TryApply(TableQuery query, IEnumerable<T> items, int totalCount)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (PendingQuery != query)
            return false;
        ArgumentNullException.ThrowIfNull(items);
        ArgumentOutOfRangeException.ThrowIfNegative(totalCount);

        var capacity = Math.Min(query.PageSize, Math.Max(0, totalCount - query.Offset));
        // Bound accidental full-dataset responses, including unbounded enumerables.
        var page = items.Take(capacity == int.MaxValue ? capacity : capacity + 1).ToArray();
        if (PendingQuery != query)
            return false;
        if (page.Length > capacity || page.Any(item => item is null))
            throw new ArgumentException("Return non-null items within the requested page and total count.", nameof(items));

        PendingQuery = null;
        Rows = TablePage<T>.Create(Columns, page.Length, i => page[i]);
        _publishingTotalFor = query.Version;
        try
        {
            Pages.SetCount(totalCount, reset: false);
        }
        finally
        {
            _publishingTotalFor = null;
        }

        // Pages.Changed runs synchronously. A newer request may have already completed,
        // so checking PendingQuery alone would allow this response to supersede it.
        if (_version != query.Version)
            return true;

        // A host may resize the page even when the page number stays the same. A count
        // of zero already supplies the empty result when SetCount clamps the last page.
        if (Pages.PageSize != query.PageSize || (totalCount > 0 && Pages.Current != query.Page))
            Refresh();
        else
            Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }

    /// <summary>Complete the current request with a host-provided, display-safe error message.</summary>
    public bool TryFail(TableQuery query, string message)
    {
        ArgumentNullException.ThrowIfNull(query);
        if (PendingQuery != query)
            return false;
        ArgumentException.ThrowIfNullOrWhiteSpace(message);
        PendingQuery = null;
        Error = message;
        Changed?.Invoke(this, EventArgs.Empty);
        return true;
    }
}
