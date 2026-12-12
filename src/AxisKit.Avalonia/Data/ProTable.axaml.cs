using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using AxisKit.Avalonia.Controls;
using AxisKit.Core.Data;

namespace AxisKit.Avalonia.Data;

/// <summary>Host-owned actions and filters with independent cross-page batch selection.</summary>
public partial class ProTable : UserControl
{
    public static readonly StyledProperty<ITableState?> SourceProperty =
        AvaloniaProperty.Register<ProTable, ITableState?>(nameof(Source));
    public static readonly StyledProperty<Control?> FiltersProperty =
        AvaloniaProperty.Register<ProTable, Control?>(nameof(Filters));
    public static readonly StyledProperty<bool> CompactProperty =
        AvaloniaProperty.Register<ProTable, bool>(nameof(Compact));

    public ITableState? Source { get => GetValue(SourceProperty); set => SetValue(SourceProperty, value); }
    public Control? Filters { get => GetValue(FiltersProperty); set => SetValue(FiltersProperty, value); }
    public bool Compact { get => GetValue(CompactProperty); set => SetValue(CompactProperty, value); }
    public object? Toolbar { get => Table.Toolbar; set => Table.Toolbar = value; }
    public Func<TableRow, int, Control?>? CellFactory
    {
        get => Table.CellFactory;
        set
        {
            Table.CellFactory = value;
            if (Source != null) Table.Configure();
        }
    }

    private static readonly Func<TableRow, object> DefaultRowKey = static row => row.Item;

    /// <summary>Supply a stable unique key for cross-page selection. Defaults to the original row object.</summary>
    public Func<TableRow, object> RowKey { get; init; } = DefaultRowKey;

    /// <summary>Create fresh controls in the pinned trailing column. Null removes that column.</summary>
    public Func<TableRow, Control>? RowActions
    {
        get => _rowActions;
        set
        {
            _rowActions = value;
            if (Source != null) Table.Configure();
        }
    }
    private Func<TableRow, Control>? _rowActions;
    public TableSelection Selection { get; } = new();
    public event EventHandler? CreateRequested;
    public event EventHandler? BatchRequested;
    public event EventHandler? RefreshRequested;

    private readonly HashSet<int> _hidden = [];
    private CheckBox _all = new();
    private bool _updating;
    private int[] _sizes = [];
    internal readonly TranslateTransform PinnedOffset = new();
    internal double ActionWidth => RowActions == null ? 0 : 128;
    internal double RowHeight => Compact ? 36 : 48;

    public ProTable()
    {
        InitializeComponent();
        Table.Features = this;
        Selection.Changed += (_, _) => UpdateChecks();
        Create.Click += (_, _) => CreateRequested?.Invoke(this, EventArgs.Empty);
        Batch.Click += (_, _) => BatchRequested?.Invoke(this, EventArgs.Empty);
        Reload.Click += (_, _) =>
        {
            if (RefreshRequested != null) RefreshRequested(this, EventArgs.Empty);
            else if (Source is IRemoteTableState remote) remote.Refresh();
            else Table.Configure();
        };
        Filter.Click += (_, _) => SetFiltersExpanded(!FilterReveal.IsExpanded);
        Density.Click += (_, _) => SetCurrentValue(CompactProperty, !Compact);
        Restore.Click += (_, _) =>
        {
            _hidden.Clear();
            Table.Configure();
            SyncColumns();
        };
        SizePicker.SelectionChanged += (_, _) =>
        {
            var i = SizePicker.SelectedIndex;
            if (!_updating && Source != null && (uint)i < (uint)_sizes.Length)
                Source.Pages.PageSize = _sizes[i];
        };
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (Table is null) return;
        if (change.Property == SourceProperty)
        {
            _hidden.Clear();
            Selection.Clear();
            Pager.Model = Source?.Pages;
            Table.Source = Source;
            ColumnOptions.Children.Clear();
            if (Source != null)
                for (var i = 0; i < Source.Columns.Count; i++)
                {
                    var column = i;
                    var check = new CheckBox { Content = Source.Columns[i].Title, IsChecked = true };
                    check.Click += (_, _) => SetColumnVisible(column, check.IsChecked == true);
                    ColumnOptions.Children.Add(check);
                }
            SyncColumns();
            SyncPage();
        }
        else if (change.Property == FiltersProperty)
        {
            FilterContent.Content = Filters;
            Filter.IsVisible = Filters != null;
            if (Filters is null) SetFiltersExpanded(false);
        }
        else if (change.Property == CompactProperty)
        {
            ToolTip.SetTip(Density, Compact ? "切换到宽松行高" : "切换到紧凑行高");
            Density.Kind = Compact ? ButtonKind.Subtle : ButtonKind.Default;
            Table.Configure();
        }
    }

    private void SetFiltersExpanded(bool expanded)
    {
        FilterReveal.IsExpanded = expanded;
        Filter.Kind = expanded ? ButtonKind.Subtle : ButtonKind.Default;
        Filter.Content = expanded ? "收起" : "筛选";
    }

    public bool IsColumnVisible(int index) => !_hidden.Contains(index);

    public void SetColumnVisible(int index, bool visible)
    {
        if (Source == null || (uint)index >= (uint)Source.Columns.Count)
            throw new ArgumentOutOfRangeException(nameof(index));
        if (visible == IsColumnVisible(index)) return;
        if (!visible && _hidden.Count == Source.Columns.Count - 1)
            throw new InvalidOperationException("At least one column must remain visible.");
        if (visible ? _hidden.Remove(index) : _hidden.Add(index))
        {
            SyncColumns();
            Table.Configure();
        }
    }

    private void SyncColumns()
    {
        for (var i = 0; i < ColumnOptions.Children.Count; i++)
        {
            var check = (CheckBox)ColumnOptions.Children[i];
            check.IsChecked = IsColumnVisible(i);
            check.IsEnabled = _hidden.Contains(i) || ColumnOptions.Children.Count - _hidden.Count > 1;
        }
    }

    private IEnumerable<object> PageKeys() =>
        TableSelection.PageKeys(Source?.Rows ?? [], RowKey == DefaultRowKey ? null : RowKey);

    internal void SyncPage()
    {
        var size = Source?.Pages.PageSize ?? 10;
        _updating = true;
        try
        {
            if (!_sizes.Contains(size))
            {
                _sizes = new[] { 10, 20, 50, size }.Distinct().Order().ToArray();
                SizePicker.ItemsSource = _sizes.Select(n => $"{n} 条 / 页").ToArray();
            }
            SizePicker.SelectedIndex = Array.IndexOf(_sizes, size);
        }
        finally { _updating = false; }
        UpdateChecks();
    }

    private void UpdateChecks()
    {
        _all.IsEnabled = Source?.Rows.Count > 0;
        _all.IsChecked = Selection.PageState(PageKeys());
        Batch.IsEnabled = Selection.Count > 0;
        Batch.Content = Selection.Count == 0 ? "批量操作" : $"批量操作 ({Selection.Count})";
        foreach (var check in Table.GetVisualDescendants().OfType<CheckBox>())
            if (check.Tag is TableRow row && check.Classes.Contains("axis-row-check"))
                check.IsChecked = Selection.Contains(RowKey(row));
    }

    internal void Decorate(Grid grid, TableRow? row)
    {
        var check = new CheckBox { HorizontalAlignment = HorizontalAlignment.Center };
        if (row == null)
        {
            _all = check;
            AutomationProperties.SetName(check, "选择本页");
            check.Click += (_, _) =>
            {
                var keys = PageKeys().ToArray();
                Selection.SetPage(keys, Selection.PageState(keys) != true);
            };
        }
        else
        {
            var key = RowKey(row);
            check.Tag = row;
            check.IsChecked = Selection.Contains(key);
            check.Classes.Add("axis-row-check");
            AutomationProperties.SetName(check, $"选择 {row.Cells[0]}");
            check.Click += (_, _) => Selection.Set(key, check.IsChecked == true);
        }
        var mark = Cell(check, row == null);
        grid.Children.Add(mark);
        if (RowActions == null) return;
        var action = Cell(row == null ? new TextBlock
        {
            Text = "操作", VerticalAlignment = VerticalAlignment.Center,
            Margin = new Thickness(12, 0), FontWeight = FontWeight.Medium
        } : RowActions(row), row == null);
        action.RenderTransform = PinnedOffset;
        action.ZIndex = 1;
        action.BorderThickness = new Thickness(1, row == null ? 0 : 1, 0, 0);
        action.Bind(Border.BackgroundProperty, action.GetResourceObservable(row == null ? "AxisSubtle" : "AxisPanel"));
        Grid.SetColumn(action, grid.ColumnDefinitions.Count - 1);
        grid.Children.Add(action);
    }

    private static Border Cell(Control child, bool header)
    {
        var cell = new Border { Child = child, BorderThickness = new Thickness(0, header ? 0 : 1, 0, 0) };
        cell.Bind(Border.BorderBrushProperty, cell.GetResourceObservable("AxisStroke"));
        return cell;
    }
}
