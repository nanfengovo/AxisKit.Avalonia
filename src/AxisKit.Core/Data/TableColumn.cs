using System.Globalization;

namespace AxisKit.Core.Data;

public enum SortDirection { None, Ascending, Descending }

public interface ITableColumn
{
    string Title { get; }
    double Width { get; }
    bool Sortable { get; }
}

/// <summary>Width zero shares remaining space. Sorting uses raw values, searching uses formatted text.</summary>
public sealed record TableColumn<T>(string Title, Func<T, object?> Value, double Width = 0,
    bool Sortable = true, Func<T, string>? Format = null, Comparison<T>? Compare = null,
    bool Searchable = true) : ITableColumn
{
    internal string Text(T item) =>
        Format?.Invoke(item) ?? Convert.ToString(Value(item), CultureInfo.CurrentCulture) ?? string.Empty;

    internal int CompareItems(T a, T b)
    {
        if (Compare is not null)
            return Compare(a, b);
        var x = Value(a);
        var y = Value(b);
        if (x is null || y is null)
            return x is null ? y is null ? 0 : -1 : 1;
        if (x is not string && x.GetType() == y.GetType() && x is IComparable comparable)
            return comparable.CompareTo(y);
        return StringComparer.CurrentCultureIgnoreCase.Compare(x.ToString(), y.ToString());
    }
}

public sealed record TableRow(object Item, IReadOnlyList<string> Cells);

/// <summary>Read the projected page without knowing the application's row type.</summary>
public interface ITableState
{
    IReadOnlyList<ITableColumn> Columns { get; }
    IReadOnlyList<TableRow> Rows { get; }
    PageState Pages { get; }
    string Search { get; set; }
    int SortColumn { get; }
    SortDirection Direction { get; }
    int SelectedIndex { get; set; }
    void ToggleSort(int column);
    event EventHandler? Changed;
    event EventHandler? SelectionChanged;
}
