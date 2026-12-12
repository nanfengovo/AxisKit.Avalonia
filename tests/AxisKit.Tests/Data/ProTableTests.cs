using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AxisKit.Avalonia.Data;
using AxisKit.Core.Data;
using Xunit.Abstractions;

namespace AxisKit.Tests.Data;

public sealed class ProTableTests(ITestOutputHelper output)
{
    [Fact]
    public void PageSelectionIsTriStateAndPreservesOtherPages()
    {
        var model = new TableSelection();
        var changes = 0;
        model.Changed += (_, _) => ++changes;
        model.SetPage([1, 2, 3], true);
        model.Set(1, true);
        Assert.True(model.PageState([1, 2]));
        Assert.Null(model.PageState([3, 4]));
        Assert.False(model.PageState([5]));
        var previous = model.Snapshot();
        model.SetPage([3, 4], false);
        Assert.Equal(3, previous.Count);
        Assert.Equal(2, model.Count);
        model.Clear();
        Assert.Equal(3, changes);
    }

    [Fact]
    public void RemotePageKeysUseRawRowsAndOnlyExplicitCellAccessFormatsValues()
    {
        var formatted = 0;
        var state = new RemoteTableState<int>(
            [new("Number", n => n, Format: n => { formatted++; return $"ID-{n}"; })]);
        state.Refresh();
        Assert.True(state.TryApply(state.PendingQuery!, [4, 9, 2], 3));
        var rows = state.Rows;
        Assert.Equal([4, 9, 2], TableSelection.PageKeys(rows).Cast<int>());
        Assert.Equal([40, 90, 20], TableSelection.PageKeys(rows, row => (int)row.Item * 10).Cast<int>());
        Assert.Equal(0, formatted);
        Assert.Equal("ID-4", TableSelection.PageKeys(rows, row => row.Cells[0]).First());
        Assert.Equal(1, formatted);
        Assert.Equal("ID-4", rows[0].Cells[0]);
        Assert.Equal(1, formatted);
    }

    [AvaloniaTheory]
    [InlineData(false)]
    [InlineData(true)]
    public void SelectingLastOfOneHundredThousandRowsDoesNotFormatThePage(bool customKey)
    {
        const int count = 100_000;
        var formatted = 0;
        var source = new TableState<int>(Enumerable.Range(1, count + 1),
            [new("Number", n => n, Format: n => { formatted++; return n.ToString(); })], pageSize: count);
        var table = customKey
            ? new ProTable { RowKey = row => -(int)row.Item, Source = source }
            : new ProTable { Source = source };
        var window = new Window { Width = 620, Height = 480, Content = table };
        window.Show();
        try
        {
            void Layout()
            {
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
            }
            void Click(Control control)
            {
                var point = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), window)!.Value;
                window.MouseMove(point);
                window.MouseDown(point, MouseButton.Left);
                window.MouseUp(point, MouseButton.Left);
                Layout();
            }

            Layout();
            var list = table.GetVisualDescendants().OfType<ListBox>().Single(l => l.Name == "Body");
            var all = table.GetVisualDescendants().OfType<CheckBox>().Single(c => AutomationProperties.GetName(c) == "选择本页");
            Assert.Equal(count, list.ItemCount);
            list.ScrollIntoView(count - 1);
            Layout();
            var last = list.ContainerFromIndex(count - 1)!.GetVisualDescendants().OfType<CheckBox>().Single();
            var before = formatted;
            Click(last);
            Assert.True(table.Selection.Contains(customKey ? -count : count));
            Assert.Null(all.IsChecked);
            output.WriteLine($"Formatted before and after selecting the last row: {before} / {formatted}.");
            Assert.InRange(formatted, before, before + 20);

            source.Pages.Current = 2;
            Layout();
            Assert.False(all.IsChecked);
            source.Pages.Current = 1;
            Layout();
            Assert.Null(all.IsChecked);
            Click(all);
            Assert.Equal(count, table.Selection.Count);
            Assert.True(all.IsChecked);
            output.WriteLine($"Formatted after page navigation and selecting the full page: {formatted}.");
            Assert.InRange(formatted, 1, 160);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void MultiSelectionFiltersRowHeightColumnsAndPagingStayInSync()
    {
        var model = new TableState<int>(Enumerable.Range(1, 100),
            [new("ID", n => n, 350), new("Name", n => n, 350)]);
        var table = new ProTable
        {
            RowActions = row => new TextBlock { Text = "Inspect", Tag = row.Item },
            Filters = new TextBlock { Text = "Filter fields" }, Source = model
        };
        var window = new Window { Width = 620, Height = 520, Content = table };
        window.Show();
        try
        {
            void Layout()
            {
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
            }
            void Click(Control control)
            {
                var host = TopLevel.GetTopLevel(control)!;
                var point = control.TranslatePoint(new Point(control.Bounds.Width / 2, control.Bounds.Height / 2), host)!.Value;
                host.MouseMove(point);
                host.MouseDown(point, MouseButton.Left);
                host.MouseUp(point, MouseButton.Left);
                Layout();
            }
            Layout();
            CheckBox All() => table.GetVisualDescendants().OfType<CheckBox>()
                .Single(c => AutomationProperties.GetName(c) == "选择本页");
            var row = table.GetVisualDescendants().OfType<CheckBox>().First(c => c.Classes.Contains("axis-row-check"));
            Click(row);
            Assert.Equal(1, table.Selection.Count);
            Assert.Null(All().IsChecked);
            Click(All());
            Assert.Equal(10, table.Selection.Count);
            Assert.True(All().IsChecked);
            model.Pages.Current = 2;
            Layout();
            Assert.False(All().IsChecked);
            Click(All());
            Assert.Equal(20, table.Selection.Count);
            Click(table.FindControl<Button>("Filter")!);
            Assert.True(table.FindControl<AxisKit.Avalonia.Controls.RevealPanel>("FilterReveal")!.IsExpanded);
            var list = table.GetVisualDescendants().OfType<ListBox>().Single(l => l.Name == "Body");
            var height = list.ContainerFromIndex(0)!.Bounds.Height;
            Click(table.FindControl<Button>("Density")!);
            Assert.True(table.Compact);
            Assert.True(list.ContainerFromIndex(0)!.Bounds.Height < height);
            var horizontal = table.GetVisualDescendants().OfType<ScrollViewer>().Single(v => v.Name == "Horizontal");
            double ActionX() => table.GetVisualDescendants().OfType<TextBlock>().First(t => t.Text == "Inspect")
                .TranslatePoint(default, table)!.Value.X;
            var x = ActionX();
            Assert.InRange(x, 0, table.Bounds.Width - 30);
            horizontal.Offset = new Vector(100, 0);
            Layout();
            Assert.True(horizontal.Offset.X > 0);
            Assert.Equal(x, ActionX(), 1);
            var columns = table.FindControl<Button>("Columns")!;
            Click(columns);
            Assert.True(columns.Flyout!.IsOpen);
            var options = table.FindControl<StackPanel>("ColumnOptions")!;
            Click((CheckBox)options.Children[1]);
            Assert.False(table.IsColumnVisible(1));
            Assert.False(options.Children[0].IsEnabled);
            Assert.Throws<InvalidOperationException>(() => table.SetColumnVisible(0, false));
            Click(table.FindControl<Button>("Restore")!);
            Assert.True(table.IsColumnVisible(1));
            columns.Flyout.Hide();
            var picker = table.FindControl<ComboBox>("SizePicker")!;
            picker.SelectedIndex = 2;
            Assert.Equal(50, model.Pages.PageSize);
            Assert.Equal(20, table.Selection.Count);
        }
        finally { window.Close(); }
    }
}
