namespace AxisKit.Core.Data;

/// <summary>
/// Single-writer, in-memory table. Indices refer to the visible page. Identity follows the original
/// input position through sorting and paging, and an optional stable key through Replace.
/// </summary>
public sealed class TableState<T> : ITableState where T : notnull
{
    private readonly Func<T, object>? _rowKey;
    private T[] _items = [];
    private int[] _filtered = [];
    private int _selected = -1;
    private string _search = "";

    public TableState(IEnumerable<T> items, IEnumerable<TableColumn<T>> columns, int pageSize = 10,
        Func<T, object>? rowKey = null)
    {
        Columns = TableColumns.Validate(columns);
        _rowKey = rowKey;
        Pages = new PageState(0, pageSize, managed: true);
        Pages.Changed += (_, _) => RefreshPage();
        Replace(items);
    }

    public event EventHandler? Changed;
    public event EventHandler? SelectionChanged;
    public IReadOnlyList<TableColumn<T>> Columns { get; }
    IReadOnlyList<ITableColumn> ITableState.Columns => Columns;
    public IReadOnlyList<TableRow> Rows { get; private set; } = [];
    public PageState Pages { get; }
    public SortDirection Direction { get; private set; }
    public int SortColumn { get; private set; } = -1;
    public bool HasSelection => _selected >= 0;
    public T? SelectedItem => HasSelection ? _items[_selected] : default;

    /// <summary>Zero-based index on the current page, or -1 for no visible selection.</summary>
    public int SelectedIndex
    {
        get
        {
            if (!HasSelection)
                return -1;
            var index = Array.IndexOf(_filtered, _selected, Pages.Offset, Rows.Count);
            return index < 0 ? -1 : index - Pages.Offset;
        }
        set
        {
            if (value < -1 || value >= Rows.Count)
                throw new ArgumentOutOfRangeException(nameof(value));
            var selected = value < 0 ? -1 : _filtered[Pages.Offset + value];
            if (_selected == selected)
                return;
            _selected = selected;
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public string Search
    {
        get => _search;
        set
        {
            value ??= "";
            if (_search == value)
                return;
            _search = value;
            Rebuild(resetPage: true);
        }
    }

    public void ToggleSort(int column)
    {
        if (!TableColumns.CanSort(Columns, column))
            return;
        (SortColumn, Direction) = TableColumns.NextSort(SortColumn, Direction, column);
        Rebuild(resetPage: true);
    }

    public void Replace(IEnumerable<T> items)
    {
        ArgumentNullException.ThrowIfNull(items);
        var next = items.ToArray();
        var selected = -1;
        var hadSelection = HasSelection;
        if (_rowKey is not null)
        {
            var previousKey = hadSelection ? _rowKey(_items[_selected]) : null;
            var keys = new HashSet<object>();
            for (var i = 0; i < next.Length; i++)
            {
                var key = _rowKey(next[i]);
                if (key is null || !keys.Add(key))
                    throw new ArgumentException("Row keys must be unique and non-null.", nameof(items));
                if (Equals(previousKey, key))
                    selected = i;
            }
        }
        _items = next;
        _selected = selected;
        Rebuild(resetPage: false);
        if (hadSelection && selected < 0)
            SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    private void Rebuild(bool resetPage)
    {
        var query = Search.Trim();
        IEnumerable<int> indices = Enumerable.Range(0, _items.Length);
        if (query.Length != 0)
            indices = indices.Where(i => Columns.Any(c => c.Searchable &&
                c.Text(_items[i]).Contains(query, StringComparison.CurrentCultureIgnoreCase)));
        if (SortColumn >= 0)
        {
            var comparer = Comparer<T>.Create(Columns[SortColumn].CompareItems);
            indices = Direction == SortDirection.Ascending
                ? indices.OrderBy(i => _items[i], comparer)
                : indices.OrderByDescending(i => _items[i], comparer);
        }

        _filtered = indices.ToArray();
        var removed = HasSelection && !_filtered.Contains(_selected);
        if (removed)
            _selected = -1;
        if (!Pages.SetCount(_filtered.Length, resetPage))
            RefreshPage();
        if (removed)
            SelectionChanged?.Invoke(this, EventArgs.Empty);
    }

    private void RefreshPage()
    {
        // Keep old page snapshots valid after Replace, sorting or navigating away.
        var items = _items;
        var indices = _filtered;
        var offset = Pages.Offset;
        Rows = TablePage<T>.Create(Columns, Math.Min(indices.Length - offset, Pages.PageSize),
            i => items[indices[offset + i]]);
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
