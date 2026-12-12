using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AxisKit.Avalonia.Data;
using AxisKit.Core;
using AxisKit.Core.Data;

namespace AxisKit.Tests.Data;

public sealed class DataControlTests
{
    [AvaloniaFact]
    public void KeyboardSortSelectionFilteringAndReattachmentStayInSync()
    {
        var table = new TableState<int>([12, 2, 6], [new("Score", n => n)], 2);
        var view = new DataTable { Source = table };
        var window = new Window { Content = view, Width = 480, Height = 260 };
        window.Show();
        try
        {
            var header = view.GetVisualDescendants().OfType<Button>().Single(c => c.Classes.Contains("axis-table-header"));
            Assert.True(header.Focus());
            window.KeyPressQwerty(PhysicalKey.Space, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.Space, RawInputModifiers.None);
            Assert.Equal(SortDirection.Ascending, table.Direction);
            Assert.True(header.IsFocused);
            var body = view.GetVisualDescendants().OfType<ListBox>().Single();
            body.SelectedIndex = 1;
            Assert.Equal(6, table.SelectedItem);
            table.Pages.Current = 2;
            Assert.Equal(-1, body.SelectedIndex);
            Assert.Equal(6, table.SelectedItem);
            var search = view.GetVisualDescendants().OfType<TextBox>().Single();
            search.Text = "404";
            Dispatcher.UIThread.RunJobs();
            Assert.Empty(table.Rows);
            Assert.Contains(view.GetVisualDescendants().OfType<TextBlock>(),
                text => text.Text == "没有匹配的记录" && text.IsVisible);
            window.Content = null;
            table.Search = "12";
            window.Content = view;
            Assert.Equal("12", search.Text);
            Assert.Equal(1, body.ItemCount);
            var replacement = new TableState<string>(["abc", "def"], [new("Name", s => s)]);
            view.Source = replacement;
            table.Search = "6";
            Assert.Equal(2, body.ItemCount);
            Assert.Equal("", search.Text);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void PagerMovesByKeyboardAndFollowsProgrammaticChanges()
    {
        var model = new PageState(300, 10);
        var pager = new Pagination { Model = model };
        var window = new Window { Content = pager, Width = 480, Height = 80 };
        window.Show();
        try
        {
            Button Current() => pager.GetVisualDescendants().OfType<Button>()
                .Single(b => b.IsVisible && b.Classes.Contains("axis-page-current"));
            Assert.True(Current().Focus());
            window.KeyPressQwerty(PhysicalKey.ArrowRight, RawInputModifiers.None);
            window.KeyReleaseQwerty(PhysicalKey.ArrowRight, RawInputModifiers.None);
            Assert.Equal(2, model.Current);
            model.Current = 29;
            Assert.Equal("29", Current().Content);
            model.TotalCount = 10;
            Assert.Equal("1", Current().Content);
        }
        finally
        {
            window.Close();
        }
    }

    [AvaloniaFact]
    public void StatisticShowsUnitsAndHidesAnEmptyDescription()
    {
        var metric = new Statistic { Title = "Latency", Value = "12.8", Suffix = "ms", Tone = Tone.Success };
        var window = new Window { Content = metric };
        window.Show();
        try
        {
            var labels = metric.GetVisualDescendants().OfType<TextBlock>().ToList();
            Assert.Contains(labels, b => b.Text == "ms");
            Assert.Contains(labels, b => b.Text == "12.8");
            Assert.Contains(labels, b => !b.IsVisible);
            metric.Description = "Last minute";
            Assert.Contains(labels, b => b.IsVisible && b.Text == "Last minute");
        }
        finally
        {
            window.Close();
        }
    }
}
