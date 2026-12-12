using System.Collections;
using System.Collections.ObjectModel;

namespace AxisKit.Core.Data;

/// <summary>Optional, indexed path for selection that bypasses the rendered-row cache.</summary>
internal interface ITablePageKeys
{
    object KeyAt(int index, Func<TableRow, object>? selector);
}

/// <summary>
/// Capture the page's source snapshot, then format only indices read by the view. The read-only
/// wrapper implements non-generic IList, so Avalonia can index it without copying the enumerable.
/// </summary>
internal sealed class TablePage<T>(
    IReadOnlyList<TableColumn<T>> columns, int count, Func<int, T> itemAt) : IList<TableRow> where T : notnull
{
    private readonly Dictionary<int, TableRow> _rows = [];

    public static IReadOnlyList<TableRow> Create(
        IReadOnlyList<TableColumn<T>> columns, int count, Func<int, T> itemAt) =>
        new Snapshot(new TablePage<T>(columns, count, itemAt));

    private sealed class Snapshot(TablePage<T> page) : ReadOnlyCollection<TableRow>(page), ITablePageKeys
    {
        public object KeyAt(int index, Func<TableRow, object>? selector) => page.KeyAt(index, selector);
    }

    // Preserve RowKey's existing TableRow contract. A custom selector can still explicitly
    // ask for display cells, but reading only Item never formats or caches an offscreen row.
    private sealed class DeferredCells(TablePage<T> page, int index) : IReadOnlyList<string>
    {
        public int Count => page.ColumnCount;
        public string this[int column] => page[index].Cells[column];
        public IEnumerator<string> GetEnumerator() => page[index].Cells.GetEnumerator();
        IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();
    }

    private int ColumnCount => columns.Count;

    private object KeyAt(int index, Func<TableRow, object>? selector)
    {
        if (selector is null) return itemAt(index);
        return selector(_rows.TryGetValue(index, out var row)
            ? row : new TableRow(itemAt(index), new DeferredCells(this, index)));
    }

    public int Count => count;

    public TableRow this[int index]
    {
        get
        {
            if ((uint)index >= (uint)Count)
                throw new ArgumentOutOfRangeException(nameof(index));
            if (_rows.TryGetValue(index, out var row))
                return row;
            var item = itemAt(index);
            var cells = new string[columns.Count];
            for (var i = 0; i < columns.Count; i++)
                cells[i] = columns[i].Text(item);
            return _rows[index] = new TableRow(item, Array.AsReadOnly(cells));
        }
        set => throw new NotSupportedException();
    }

    public int IndexOf(TableRow item)
    {
        // A row's Cells belongs to its projection. Looking up an old selection should never
        // materialize the rest of this page, especially when a filter invalidates the old row.
        foreach (var (index, row) in _rows)
            if (row == item)
                return index;
        return -1;
    }

    public bool Contains(TableRow item) => IndexOf(item) >= 0;

    public IEnumerator<TableRow> GetEnumerator()
    {
        for (var i = 0; i < Count; i++)
            yield return this[i];
    }

    IEnumerator IEnumerable.GetEnumerator() => GetEnumerator();

    public void CopyTo(TableRow[] array, int arrayIndex)
    {
        ArgumentNullException.ThrowIfNull(array);
        ArgumentOutOfRangeException.ThrowIfNegative(arrayIndex);
        if (array.Length - arrayIndex < Count)
            throw new ArgumentException("Insufficient space for the requested page.", nameof(array));
        for (var i = 0; i < Count; i++)
            array[arrayIndex + i] = this[i];
    }

    public bool IsReadOnly => true;
    public void Add(TableRow item) => throw new NotSupportedException();
    public void Clear() => throw new NotSupportedException();
    public void Insert(int index, TableRow item) => throw new NotSupportedException();
    public bool Remove(TableRow item) => throw new NotSupportedException();
    public void RemoveAt(int index) => throw new NotSupportedException();
}
