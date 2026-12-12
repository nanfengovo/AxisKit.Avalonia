using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AxisKit.Avalonia.Data;
using AxisKit.Core.Data;

namespace AxisKit.Tests.Data;

public sealed class RemoteTableTests
{
    private static RemoteTableState<int> Create() =>
        new([new("ID", x => x), new("Label", x => x, Sortable: false)], pageSize: 2);

    [Fact]
    public void NavigationSortingAndFilteringIssueOneRequestEachAndPreserveServerOrder()
    {
        var table = Create();
        var requests = new List<TableQuery>();
        table.QueryRequested += (_, query) => requests.Add(query);
        Assert.False(table.IsLoading);
        table.Refresh();
        var initial = Assert.Single(requests);
        Assert.Equal((1, 2, 0, -1, SortDirection.None),
            (initial.Page, initial.PageSize, initial.Offset, initial.SortColumn, initial.Direction));
        Assert.True(table.TryApply(initial, [31, 14], 12));
        Assert.Single(requests);
        table.SelectedIndex = 1;
        Assert.Equal(14, table.SelectedItem);
        table.Pages.Current = 5;
        Assert.False(table.HasSelection);
        Assert.Empty(table.Rows);
        Assert.Equal(8, requests[1].Offset);
        table.Pages.PageSize = 4;
        Assert.Equal((3, 4, 8), (requests[2].Page, requests[2].PageSize, requests[2].Offset));

        table.Search = "  label  ";
        Assert.Equal(("label", 1), (requests[3].Search, requests[3].Page));
        table.ToggleSort(1);
        Assert.Equal(4, requests.Count);
        table.ToggleSort(0);
        Assert.Equal((0, SortDirection.Ascending), (requests[4].SortColumn, requests[4].Direction));
        Assert.True(table.TryApply(requests[4], [9, 5, 7, 1], 8));
        Assert.Equal([9, 5, 7, 1], table.Rows.Select(row => (int)row.Item));
        table.Pages.Current = 2;
        table.ToggleSort(0);
        Assert.Equal((1, SortDirection.Descending), (requests[6].Page, requests[6].Direction));
        table.ToggleSort(0);
        Assert.Equal((-1, SortDirection.None), (requests[7].SortColumn, requests[7].Direction));
        Assert.Equal(Enumerable.Range(1, 8).Select(i => (long)i), requests.Select(q => q.Version));
    }

    [Fact]
    public void ForeignDuplicateAndOutOfOrderResponsesAreIgnoredEvenWithIdenticalQueries()
    {
        var table = Create();
        var other = Create();
        table.Refresh();
        other.Refresh();
        var first = table.PendingQuery!;
        var foreign = other.PendingQuery!;
        Assert.Equal(first.Version, foreign.Version);
        Assert.False(table.TryApply(foreign, [1], 1));
        table.Refresh();
        var next = table.PendingQuery!;
        Assert.False(table.TryApply(first, NeverEnumerate(), 10));
        Assert.False(table.TryFail(first, "stale"));
        Assert.True(table.IsLoading);
        Assert.Null(table.Error);
        Assert.True(table.TryApply(next, [10], 1));
        Assert.False(table.TryApply(next, [12], 1));
        Assert.False(table.TryFail(first, "late failure"));
        Assert.Equal(10, Assert.Single(table.Rows).Item);
        Assert.False(table.IsLoading);
        Assert.Null(table.Error);

        static IEnumerable<int> NeverEnumerate() =>
            Enumerable.Range(1, 1).Select<int, int>(_ => throw new InvalidOperationException());
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ResizeDuringTotalNotificationRequestsOnePageWithTheNewSize(bool synchronous)
    {
        var table = Create();
        var requests = new List<TableQuery>();
        table.QueryRequested += (_, query) =>
        {
            requests.Add(query);
            if (synchronous && query.PageSize == 1)
                Assert.True(table.TryApply(query, [42], 10));
        };
        table.Refresh();
        var first = Assert.Single(requests);
        table.Pages.Changed += (_, _) =>
        {
            if (table.Pages.TotalCount > 0)
                table.Pages.PageSize = 1;
        };

        Assert.True(table.TryApply(first, [1, 2], 10));

        Assert.Equal(2, requests.Count);
        var resized = requests[1];
        Assert.Equal((1, 1, 0), (resized.Page, resized.PageSize, resized.Offset));
        if (!synchronous)
        {
            Assert.Empty(table.Rows);
            Assert.Same(resized, table.PendingQuery);
            Assert.True(table.TryApply(resized, [42], 10));
        }
        Assert.Null(table.PendingQuery);
        Assert.Equal(42, Assert.Single(table.Rows).Item);
        Assert.False(table.TryApply(first, [1, 2], 10));
    }

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void ExplicitRequestInsideTotalNotificationSupersedesOuterPageCorrection(bool synchronous)
    {
        var table = Create();
        var requests = new List<TableQuery>();
        table.QueryRequested += (_, query) =>
        {
            requests.Add(query);
            if (synchronous && query.Page == 3)
                Assert.True(table.TryApply(query, [93], 11));
        };
        table.Refresh();
        var first = Assert.Single(requests);
        table.Pages.Changed += (_, _) =>
        {
            if (table.Pages.TotalCount != 10 || table.Pages.PageSize != 2)
                return;
            table.Pages.PageSize = 1;
            table.Pages.Current = 3;
            table.Refresh();
        };

        Assert.True(table.TryApply(first, [1, 2], 10));

        Assert.Equal(2, requests.Count);
        var replacement = requests[1];
        Assert.Equal((3, 1, 2), (replacement.Page, replacement.PageSize, replacement.Offset));
        if (!synchronous)
        {
            Assert.Same(replacement, table.PendingQuery);
            Assert.True(table.TryApply(replacement, [93], 11));
        }
        Assert.Null(table.PendingQuery);
        Assert.Equal(11, table.Pages.TotalCount);
        Assert.Equal(93, Assert.Single(table.Rows).Item);
        Assert.Equal(2, requests.Count);
    }

    [Fact]
    public void SearchDuringTotalNotificationStillQueriesWhenItReturnsToTheOriginalPage()
    {
        var table = Create();
        var requests = new List<TableQuery>();
        table.QueryRequested += (_, query) => requests.Add(query);
        table.Refresh();
        var first = Assert.Single(requests);
        var adjusted = false;
        table.Pages.Changed += (_, _) =>
        {
            if (adjusted) return;
            adjusted = true;
            table.Pages.Current = 2;
            table.Search = "latest";
        };

        Assert.True(table.TryApply(first, [1, 2], 10));

        Assert.Equal(2, requests.Count);
        Assert.Equal((1, "latest"), (requests[1].Page, requests[1].Search));
        Assert.Same(requests[1], table.PendingQuery);
        Assert.Empty(table.Rows);
    }

    [Fact]
    public void ShrinkingTotalRequestsLastPageOnceAndZeroTotalNeedsNoFollowUp()
    {
        var table = Create();
        var requests = new List<TableQuery>();
        table.QueryRequested += (_, query) => requests.Add(query);
        table.Refresh();
        table.TryApply(requests[0], [1, 2], 12);
        table.Pages.Current = 6;
        Assert.True(table.TryApply(requests[1], [], 5));
        Assert.Equal(3, requests.Count);
        Assert.Equal(3, requests[2].Page);
        Assert.True(table.IsLoading);
        Assert.True(table.TryApply(requests[2], [5], 5));
        Assert.Equal(5, Assert.Single(table.Rows).Item);
        table.Refresh();
        Assert.True(table.TryApply(requests[3], [], 0));
        Assert.Equal(4, requests.Count);
        Assert.Equal(1, table.Pages.Current);
        Assert.False(table.IsLoading);
        Assert.Empty(table.Rows);
    }

    [Fact]
    public void InvalidResponseCanBeReportedAndRetriedAndPageCountRemainsManaged()
    {
        var table = Create();
        table.Refresh();
        var query = table.PendingQuery!;
        Assert.Throws<ArgumentOutOfRangeException>(() => table.TryApply(query, [], -1));
        Assert.Throws<ArgumentException>(() => table.TryApply(query, [1, 2], 1));
        Assert.Throws<ArgumentException>(() => table.TryApply(query, Enumerable.Range(0, int.MaxValue), 10));
        Assert.Throws<InvalidOperationException>(() => table.Pages.TotalCount = 1);
        Assert.Throws<ArgumentOutOfRangeException>(() => table.SelectedIndex = 0);
        Assert.True(table.TryFail(query, "Try again"));
        Assert.Equal("Try again", table.Error);
        Assert.False(table.IsLoading);
        Assert.False(table.TryApply(query, [4], 1));
        table.Refresh();
        Assert.Null(table.Error);
        var items = new[] { 4, 1 };
        Assert.True(table.TryApply(table.PendingQuery!, items, 2));
        items[0] = 99;
        Assert.Equal(4, table.Rows[0].Item);
    }

    [Fact]
    public void LazyRowsKeepTheirSourceSnapshotAfterPagingSortingAndReplace()
    {
        var formatted = 0;
        var state = new TableState<int>([4, 3, 2, 1],
            [new("Number", n => n, Format: n => { formatted++; return n.ToString(); })], 2);
        var original = state.Rows;
        state.Pages.Current = 2;
        var second = state.Rows;
        state.ToggleSort(0);
        var sorted = state.Rows;
        state.Replace([42]);
        Assert.Equal(0, formatted);
        Assert.Equal(4, original[0].Item);
        Assert.Same(original[0], original[0]);
        Assert.Equal(2, second[0].Item);
        Assert.Equal(1, sorted[0].Item);
        Assert.Equal(42, state.Rows[0].Item);
        Assert.Equal(4, formatted);
    }

    [AvaloniaFact]
    public void DataTableDisplaysLoadingErrorAndLatestHostPageThroughTheExistingSource()
    {
        var table = Create();
        var view = new DataTable { Source = table };
        var window = new Window { Content = view, Width = 520, Height = 300 };
        window.Show();
        try
        {
            var list = view.GetVisualDescendants().OfType<ListBox>().Single();
            var search = view.GetVisualDescendants().OfType<TextBox>().Single();
            var message = view.GetVisualDescendants().OfType<TextBlock>().Single(t => t.Name == "Empty");
            table.Refresh();
            var old = table.PendingQuery!;
            Assert.True(message.IsVisible);
            Assert.Equal("正在加载…", message.Text);
            search.Text = "abc";
            Dispatcher.UIThread.RunJobs();
            var current = table.PendingQuery!;
            Assert.Equal("abc", current.Search);
            Assert.False(table.TryApply(old, [1, 2], 30));
            Assert.True(table.TryFail(current, "请重试"));
            Assert.Equal("请重试", message.Text);
            table.Refresh();
            Assert.True(table.TryApply(table.PendingQuery!, [4, 2], 100_000));
            Assert.False(message.IsVisible);
            Assert.Equal(2, list.ItemCount);
            list.SelectedIndex = 1;
            Assert.Equal(2, table.SelectedItem);
            table.Pages.Current = 8;
            Assert.Equal(-1, list.SelectedIndex);
            Assert.Equal(14, table.PendingQuery!.Offset);
        }
        finally
        {
            window.Close();
        }
    }
}
