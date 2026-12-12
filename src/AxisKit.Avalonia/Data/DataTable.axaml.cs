using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using AxisKit.Core.Data;

namespace AxisKit.Avalonia.Data;

/// <summary>A single-selection table for local or host-supplied pages. The source owns search, sorting, pagination and selection.</summary>
public partial class DataTable : UserControl
{
    public static readonly StyledProperty<object?> ToolbarProperty =
        AvaloniaProperty.Register<DataTable, object?>(nameof(Toolbar));

    /// <summary>Optional host controls to the right of search, for example filters or export.</summary>
    public object? Toolbar { get => GetValue(ToolbarProperty); set => SetValue(ToolbarProperty, value); }

    public static readonly StyledProperty<ITableState?> SourceProperty =
        AvaloniaProperty.Register<DataTable, ITableState?>(nameof(Source));
    public static readonly StyledProperty<bool> ShowSearchProperty =
        AvaloniaProperty.Register<DataTable, bool>(nameof(ShowSearch), true);
    public static readonly StyledProperty<bool> ShowPaginationProperty =
        AvaloniaProperty.Register<DataTable, bool>(nameof(ShowPagination), true);

    public ITableState? Source { get => GetValue(SourceProperty); set => SetValue(SourceProperty, value); }
    public bool ShowSearch { get => GetValue(ShowSearchProperty); set => SetValue(ShowSearchProperty, value); }
    public bool ShowPagination { get => GetValue(ShowPaginationProperty); set => SetValue(ShowPaginationProperty, value); }

    /// <summary>Optional factory for custom cells. Supply before assigning Source. Null uses the formatted text.</summary>
    public Func<TableRow, int, Control?>? CellFactory { get; set; }

    internal ProTable? Features { get; set; }
    private bool _updating;
    private double _minimumWidth;

    public DataTable()
    {
        InitializeComponent();
        SearchBox.TextChanged += (_, _) =>
        {
            if (!_updating && Source is { } source)
                source.Search = SearchBox.Text ?? "";
        };
        Body.SelectionChanged += (_, _) =>
        {
            if (!_updating && Source is { } source)
                source.SelectedIndex = Body.SelectedIndex;
        };
        Horizontal.SizeChanged += (_, _) => Fit();
        Horizontal.ScrollChanged += (_, _) =>
        {
            if (Features is { } features)
                features.PinnedOffset.X = Math.Min(0, Horizontal.Offset.X + Horizontal.Viewport.Width - Horizontal.Extent.Width);
        };
        Configure();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Subscribe(Source);
        Refresh();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Unsubscribe(Source);
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (Body is null)
            return;
        if (change.Property == ToolbarProperty)
        {
            Actions.Content = Toolbar;
            Actions.IsVisible = Toolbar != null;
        }
        if (change.Property == SourceProperty)
        {
            if (this.IsAttachedToVisualTree())
            {
                Unsubscribe(change.OldValue as ITableState);
                Subscribe(Source);
            }
            Configure();
        }
        else if (change.Property == ShowSearchProperty)
            SearchBox.IsVisible = ShowSearch;
        else if (change.Property == ShowPaginationProperty)
            Pager.IsVisible = ShowPagination;
    }

    private void Subscribe(ITableState? source)
    {
        if (source is null)
            return;
        source.Changed += OnDataChanged;
        source.SelectionChanged += OnSelectionChanged;
    }

    private void Unsubscribe(ITableState? source)
    {
        if (source is null)
            return;
        source.Changed -= OnDataChanged;
        source.SelectionChanged -= OnSelectionChanged;
    }

    private void OnDataChanged(object? sender, EventArgs e) => Refresh();

    private void OnSelectionChanged(object? sender, EventArgs e) =>
        Body.SelectedIndex = Source?.SelectedIndex ?? -1;

    internal void Configure()
    {
        Actions.Content = Toolbar;
        Actions.IsVisible = Toolbar != null;
        Pager.Model = Source?.Pages;
        SearchBox.IsVisible = ShowSearch;
        Pager.IsVisible = ShowPagination;
        Header.Children.Clear();
        var columns = Source?.Columns ?? [];
        _minimumWidth = columns.Where((_, i) => Features?.IsColumnVisible(i) != false)
            .Sum(c => c.Width > 0 ? c.Width : 96);
        if (Features is { } pro) _minimumWidth += 44 + pro.ActionWidth;
        Fit();
        Header.ColumnDefinitions = Definitions(columns);
        for (var i = 0; i < columns.Count; i++)
        {
            var index = i;
            var title = Text(columns[i].Title);
            Control cell = title;
            if (columns[i].Sortable)
            {
                var button = new Button { Content = title };
                button.Classes.Add("axis-table-header");
                button.Click += (_, _) => Source?.ToggleSort(index);
                cell = button;
            }
            else
            {
                title.FontWeight = FontWeight.SemiBold;
                title.Margin = new Thickness(12, 6);
                title.MinHeight = 22;
            }
            Grid.SetColumn(cell, i + (Features == null ? 0 : 1));
            cell.IsVisible = Features?.IsColumnVisible(i) != false;
            Header.Children.Add(cell);
        }
        Features?.Decorate(Header, null);
        // Discard containers for the old schema before installing the new template.
        _updating = true;
        try
        {
            Body.ItemsSource = null;
            // Avalonia also builds the template with a null item while recycling a row.
            Body.ItemTemplate = new FuncDataTemplate<TableRow>((row, _) =>
                row is null ? null : CreateRow(columns, row));
        }
        finally
        {
            _updating = false;
        }
        Refresh();
    }

    private void Fit() => Sheet.Width = Math.Max(_minimumWidth, Horizontal.Bounds.Width);

    private void Refresh()
    {
        _updating = true;
        try
        {
            var source = Source;
            var query = source?.Search ?? "";
            if (SearchBox.Text != query)
                SearchBox.Text = query;
            Body.ItemsSource = source?.Rows;
            Body.SelectedIndex = source?.SelectedIndex ?? -1;
            Empty.IsVisible = source is null || source.Rows.Count == 0;
            Empty.Text = source switch
            {
                IRemoteTableState { IsLoading: true } => "正在加载…",
                IRemoteTableState { Error: { } message } => message,
                _ => string.IsNullOrWhiteSpace(query) ? "暂无数据" : "没有匹配的记录"
            };
            Features?.SyncPage();
            if (source is null)
                return;

            for (var i = 0; i < source.Columns.Count; i++)
            {
                if (Header.Children[i] is not Button { Content: TextBlock text } button)
                    continue;
                var title = source.Columns[i].Title;
                var state = source.SortColumn == i ? source.Direction : SortDirection.None;
                var (icon, description) = state switch
                {
                    SortDirection.Ascending => ("↑", "已升序，按下切换降序"),
                    SortDirection.Descending => ("↓", "已降序，按下恢复原序"),
                    _ => ("↕", "按下升序排列")
                };
                text.Text = $"{title}  {icon}";
                button.Classes.Set("axis-sorted", state != SortDirection.None);
                AutomationProperties.SetName(button, $"{title}，{description}");
            }
        }
        finally
        {
            _updating = false;
        }
    }

    private static TextBlock Text(string value) => new()
    {
        Text = value,
        TextTrimming = TextTrimming.CharacterEllipsis,
        VerticalAlignment = VerticalAlignment.Center
    };

    private ColumnDefinitions Definitions(IReadOnlyList<ITableColumn> columns)
    {
        var definitions = new ColumnDefinitions();
        if (Features != null) definitions.Add(new ColumnDefinition(new GridLength(44)));
        var flexible = false;
        for (var i = 0; i < columns.Count; i++)
        {
            var width = columns[i].Width;
            var length = Features?.IsColumnVisible(i) == false ? new GridLength(0)
                : width == 0 ? GridLength.Star : new GridLength(width);
            flexible |= length.IsStar;
            definitions.Add(new ColumnDefinition(length));
        }
        if (Features is { ActionWidth: > 0 } pro)
        {
            if (!flexible) definitions.Add(new ColumnDefinition(GridLength.Star));
            definitions.Add(new ColumnDefinition(new GridLength(pro.ActionWidth)));
        }
        return definitions;
    }

    private Grid CreateRow(IReadOnlyList<ITableColumn> columns, TableRow row)
    {
        var grid = new Grid { ColumnDefinitions = Definitions(columns) };
        if (Features != null) grid.MinHeight = Features.RowHeight;
        for (var i = 0; i < columns.Count; i++)
        {
            if (Features?.IsColumnVisible(i) == false) continue;
            var value = CellFactory?.Invoke(row, i) ?? Text(row.Cells[i]);
            var cell = new Border { Padding = new Thickness(12, Features?.Compact == true ? 3 : 9), Child = value, BorderThickness = new Thickness(0, 1, 0, 0) };
            cell.Bind(Border.BorderBrushProperty, cell.GetResourceObservable("AxisStroke"));
            AutomationProperties.SetName(cell, $"{columns[i].Title} {row.Cells[i]}");
            Grid.SetColumn(cell, i + (Features == null ? 0 : 1));
            grid.Children.Add(cell);
        }
        Features?.Decorate(grid, row);
        return grid;
    }
}
