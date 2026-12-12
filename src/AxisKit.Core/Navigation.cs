namespace AxisKit.Core;

public sealed record NavItem(string Key, string Title, string Group = "", string Alias = "");
public sealed record NavRow(NavItem Item, bool ShowGroup)
{
    public string Group => Item.Group;
    public string Title => Item.Title;
    public string Alias => Item.Alias;
}

/// <summary>Search affects visibility only. A hidden selection becomes visible again when the filter clears.</summary>
public sealed class NavigationState
{
    private readonly NavItem[] _items;
    public string? SelectedKey { get; private set; }
    public IReadOnlyList<NavRow> Visible { get; private set; }
    public event EventHandler? Changed;

    public NavigationState(IEnumerable<NavItem> items, string? initialKey = null)
    {
        _items = items.ToArray();
        if (_items.Any(i => string.IsNullOrWhiteSpace(i.Key)) ||
            _items.Select(i => i.Key).Distinct(StringComparer.Ordinal).Count() != _items.Length)
            throw new ArgumentException("Menu keys must be unique and non-empty.", nameof(items));
        Visible = Filtered("");
        if (initialKey != null) Select(initialKey);
    }

    public void Select(string key)
    {
        if (!_items.Any(i => i.Key == key)) throw new ArgumentException("Unknown menu key.", nameof(key));
        if (SelectedKey == key) return;
        SelectedKey = key;
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Filter(string? search)
    {
        Visible = Filtered(search?.Trim() ?? "");
        Changed?.Invoke(this, EventArgs.Empty);
    }

    private IReadOnlyList<NavRow> Filtered(string search)
    {
        var rows = new List<NavRow>();
        string? previous = null;
        foreach (var item in _items)
        {
            if (!$"{item.Title} {item.Alias} {item.Group} {item.Key}".Contains(search, StringComparison.OrdinalIgnoreCase)) continue;
            rows.Add(new(item, item.Group.Length > 0 && item.Group != previous));
            previous = item.Group;
        }
        return rows.AsReadOnly();
    }
}
