namespace AxisKit.Core.Data;

/// <summary>Batch selection persists independently of focus, sort order and page navigation.</summary>
public sealed class TableSelection
{
    private readonly HashSet<object> _keys = [];
    public event EventHandler? Changed;
    public int Count => _keys.Count;
    public bool Contains(object key) => _keys.Contains(key);
    public IReadOnlyList<object> Snapshot() => _keys.ToArray();

    /// <summary>Read keys in current page order. Built-in pages avoid formatting unvisited rows.</summary>
    public static IEnumerable<object> PageKeys(IReadOnlyList<TableRow> rows, Func<TableRow, object>? selector = null)
    {
        ArgumentNullException.ThrowIfNull(rows);
        if (rows is ITablePageKeys indexed)
        {
            for (var i = 0; i < rows.Count; i++)
                yield return indexed.KeyAt(i, selector);
        }
        else
        {
            foreach (var row in rows)
                yield return selector is null ? row.Item : selector(row);
        }
    }

    public void Set(object key, bool selected)
    {
        ArgumentNullException.ThrowIfNull(key);
        if (selected ? _keys.Add(key) : _keys.Remove(key))
            Changed?.Invoke(this, EventArgs.Empty);
    }

    public void SetPage(IEnumerable<object> keys, bool selected)
    {
        ArgumentNullException.ThrowIfNull(keys);
        var page = keys as object[] ?? keys.ToArray();
        if (page.Any(key => key is null))
            throw new ArgumentException("Selection keys must be non-null.", nameof(keys));
        var before = Count;
        if (selected) _keys.UnionWith(page);
        else _keys.ExceptWith(page);
        if (Count != before)
            Changed?.Invoke(this, EventArgs.Empty);
    }

    public bool? PageState(IEnumerable<object> keys)
    {
        ArgumentNullException.ThrowIfNull(keys);
        if (Count == 0) return false;
        bool? result = null;
        foreach (var key in keys)
        {
            var selected = Contains(key);
            if (result.HasValue && result != selected) return null;
            result = selected;
        }
        return result ?? false;
    }

    public void Clear()
    {
        if (Count == 0) return;
        _keys.Clear();
        Changed?.Invoke(this, EventArgs.Empty);
    }
}
