using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AxisKit.Avalonia.Data;
using AxisKit.Core.Data;
using Xunit.Abstractions;

namespace AxisKit.Tests.Data;

public sealed class DataTableVirtualizationTests(ITestOutputHelper output)
{
    [AvaloniaFact]
    public void OneHundredThousandRowsOnlyRealizeAndFormatTheViewport()
    {
        const int count = 100_000;
        var formatted = 0;
        var created = 0;
        var state = new TableState<int>(Enumerable.Range(1, count),
            [new("Number", n => n, Format: n => { formatted++; return n.ToString(); })], pageSize: count);
        Assert.Equal(0, formatted);
        var table = new DataTable
        {
            CellFactory = (_, _) => { created++; return null; },
            Source = state
        };
        var window = new Window { Content = table, Width = 520, Height = 360 };
        window.Show();
        try
        {
            var body = table.GetVisualDescendants().OfType<ListBox>().Single();
            Assert.Equal(count, body.ItemCount);
            Assert.IsType<VirtualizingStackPanel>(body.ItemsPanelRoot);

            void CheckViewport(int expectedIndex)
            {
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                var realized = body.GetRealizedContainers().ToArray();
                output.WriteLine($"Index {expectedIndex}: {realized.Length} realized, {created} templates, {formatted} formatted.");
                Assert.Contains(realized, item => body.IndexFromContainer(item) == expectedIndex);
                Assert.InRange(realized.Length, 1, 40);
                Assert.InRange(created, 1, 160);
                Assert.InRange(formatted, 1, 160);
            }

            CheckViewport(0);
            body.ScrollIntoView(count - 1);
            CheckViewport(count - 1);
            body.SelectedIndex = count - 1;
            Dispatcher.UIThread.RunJobs(); // Let ListBox complete its selection-driven scroll first.
            Assert.Equal(count, state.SelectedItem);
            body.ScrollIntoView(0);
            CheckViewport(0);
            Assert.Equal(count, state.SelectedItem);
        }
        finally
        {
            window.Close();
        }
    }
}
