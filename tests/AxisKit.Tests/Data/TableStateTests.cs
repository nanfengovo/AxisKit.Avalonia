using AxisKit.Core.Data;

namespace AxisKit.Tests.Data;

public sealed class TableStateTests
{
    private sealed record Row(string Id, int Score);

    private static TableState<Row> Sample() => new(
        [new("A", 12), new("B", 2), new("C", 2), new("D", 90)],
        [new("ID", x => x.Id), new("Score", x => x.Score, Format: x => $"{x.Score} ms")],
        pageSize: 2, rowKey: x => x.Id);

    [Fact]
    public void SortIsStableWithNumericValuesAndFormattedLabels()
    {
        var table = Sample();
        table.ToggleSort(1);
        Assert.Equal(["B", "C"], table.Rows.Select(r => r.Cells[0]));
        table.ToggleSort(1);
        Assert.Equal(["D", "A"], table.Rows.Select(r => r.Cells[0]));
        table.ToggleSort(1);
        Assert.Equal(-1, table.SortColumn);
        Assert.Equal(["A", "B"], table.Rows.Select(r => r.Cells[0]));
        table.Pages.Current = 2;
        table.Search = "  12 MS ";
        Assert.Equal(1, table.Pages.Current);
        Assert.Equal("A", Assert.Single(table.Rows).Cells[0]);
        table.Search = "nothing";
        Assert.Empty(table.Rows);
        Assert.Equal(0, table.Pages.TotalCount);
        Assert.False(table.Pages.HasNext);
    }

    [Fact]
    public void SelectionSurvivesPagingSortingAndReplacementWithTheSameKey()
    {
        var table = Sample();
        table.SelectedIndex = 0;
        table.ToggleSort(1);
        Assert.Equal(-1, table.SelectedIndex);
        Assert.Equal("A", table.SelectedItem?.Id);
        table.Pages.Current = 2;
        Assert.Equal(0, table.SelectedIndex);
        table.Replace([new("A", 14), new("Z", 13)]);
        Assert.Equal(1, table.SelectedIndex);
        Assert.Equal(14, table.SelectedItem?.Score);
        Assert.Throws<ArgumentException>(() => table.Replace([new("B", 1), new("B", 2)]));
        Assert.Equal("A", table.SelectedItem?.Id);
        table.Search = "Z";
        Assert.False(table.HasSelection);
        Assert.Equal(-1, table.SelectedIndex);
        Assert.Throws<ArgumentOutOfRangeException>(() => table.SelectedIndex = 2);
    }

    [Fact]
    public void SortingAndSearchRespectOptOut()
    {
        var table = new TableState<int>([2, 1], [new("ID", n => n, Sortable: false, Searchable: false)]);
        table.ToggleSort(0);
        Assert.Equal(SortDirection.None, table.Direction);
        table.Search = "2";
        Assert.Empty(table.Rows);
        Assert.Throws<InvalidOperationException>(() => table.Pages.TotalCount = 99);
    }

    [Fact]
    public void PageResizingRetainsTheOldFirstRowAndClampsAtBothEnds()
    {
        var pages = new PageState(int.MaxValue, 1) { Current = int.MaxValue };
        Assert.False(pages.HasNext);
        Assert.Equal(int.MaxValue - 1, pages.Offset);
        pages.PageSize = 2;
        Assert.Equal(int.MaxValue - 1, pages.Offset);
        pages.TotalCount = 7;
        Assert.Equal(4, pages.Current);
        pages.Current = -50;
        Assert.Equal(1, pages.Current);
        Assert.Throws<ArgumentOutOfRangeException>(() => pages.PageSize = 0);
    }
}
