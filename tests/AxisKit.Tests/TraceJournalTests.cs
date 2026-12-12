using System.Collections;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Threading;
using AxisKit.Avalonia.Controls;
using AxisKit.Core;
using Xunit.Abstractions;

namespace AxisKit.Tests;

public sealed class TraceJournalTests(ITestOutputHelper output)
{
    private static readonly DateTimeOffset Time = new(2026, 1, 2, 4, 5, 6, 789, TimeSpan.FromHours(8));

    private static TraceEntry Entry(int id, Tone tone = Tone.Info) =>
        new(Time, "Importer", $"Record {id}", "Loaded successfully", tone, "batch-a");

    [Fact]
    public void SharedSnapshotsAreReadOnlyNewestFirstAndSurviveEviction()
    {
        var journal = new TraceJournal(2);
        var first = Entry(1, Tone.Warning);
        var second = Entry(2);
        journal.Add(first);
        journal.Add(second);
        var before = journal.Snapshot();
        var filtered = journal.Snapshot(" batch-A  ", Tone.Warning);
        Assert.Same(before, journal.Snapshot("  "));
        Assert.True(Assert.IsAssignableFrom<IList>(before).IsReadOnly);
        Assert.True(Assert.IsAssignableFrom<IList>(filtered).IsReadOnly);
        journal.Add(Entry(3));
        var after = journal.Snapshot();
        Assert.NotSame(before, after);
        Assert.Same(after, journal.Snapshot());
        Assert.Equal([second, first], before);
        Assert.Same(first, Assert.Single(filtered));
        Assert.Equal("Record 3", after[0].Summary);
        Assert.Same(second, after[1]);
        Assert.Empty(journal.Snapshot(tone: Tone.Warning));
    }

    [Fact]
    public void MatchingKeepsAllFieldsAndDoesNotAllocatePerEntry()
    {
        var entry = Entry(42, Tone.Warning);
        string[] queries = ["importer", "ReCoRd 42", "SUCCESS", "BaTcH-A", "warn", "04:05:06.789", ":05:", ".78", ""];
        Assert.All(queries, query => Assert.True(entry.Matches(query)));
        Assert.False(entry.Matches("20:05:06.789"));
        Assert.False(entry.Matches("missing"));
        Assert.False(entry.Matches("Record 42Loaded"));

        // Exercise hits, misses and clock formatting outside all test framework assertions.
        var hits = 0;
        var start = GC.GetAllocatedBytesForCurrentThread();
        for (var i = 0; i < 1_000; i++)
        {
            if (entry.Matches("missing")) hits++;
            if (entry.Matches(".78")) hits++;
            if (entry.Matches("BATCH")) hits++;
        }
        var allocated = GC.GetAllocatedBytesForCurrentThread() - start;
        output.WriteLine($"3,000 Matches calls allocated {allocated} bytes on the current thread.");
        Assert.Equal(2_000, hits);
        Assert.Equal(0L, allocated);
    }

    [Fact]
    public void ConcurrentReadersSeeStableBoundedResults()
    {
        var journal = new TraceJournal(128);
        Parallel.For(0, 1_024, id =>
        {
            journal.Add(Entry(id, id % 2 == 0 ? Tone.Warning : Tone.Info));
            if (id % 32 != 0) return;
            var snapshot = journal.Snapshot();
            var head = snapshot[0];
            var result = journal.Snapshot("Record", Tone.Warning);
            Assert.All(result, item => Assert.Equal(Tone.Warning, item.Tone));
            Assert.InRange(snapshot.Count, 1, journal.Capacity);
            Assert.Same(head, snapshot[0]);
        });
        Assert.Equal(journal.Capacity, journal.Snapshot().Distinct().Count());
    }

    [AvaloniaFact]
    public void TraceViewerVirtualizesOneHundredThousandEntriesAndRestoresSelection()
    {
        const int count = 100_000;
        var journal = new TraceJournal(count);
        for (var i = 1; i <= count; i++)
            journal.Add(Entry(i));
        var initial = journal.Snapshot();
        var viewer = new TraceViewer { Journal = journal, FollowLatest = true };
        var rows = viewer.FindControl<ListBox>("Rows")!;
        var prepared = 0;
        rows.ContainerPrepared += (_, _) => prepared++;
        var window = new Window { Content = viewer, Width = 960, Height = 340 };
        window.Show();
        try
        {
            void CheckViewport(int index)
            {
                window.UpdateLayout();
                Dispatcher.UIThread.RunJobs();
                window.UpdateLayout();
                var containers = rows.GetRealizedContainers().ToArray();
                output.WriteLine($"Index {index}: {containers.Length} realized, {prepared} prepared in total.");
                Assert.InRange(containers.Length, 1, 60);
                Assert.InRange(prepared, 1, 240);
                Assert.Contains(containers, item => rows.IndexFromContainer(item) == index);
            }

            Assert.Equal(count, rows.ItemCount);
            Assert.IsType<VirtualizingStackPanel>(rows.ItemsPanelRoot);
            Assert.Same(initial, rows.ItemsSource);
            Assert.Same(initial[0], viewer.SelectedEntry);
            CheckViewport(0);

            rows.ScrollIntoView(count - 1);
            CheckViewport(count - 1);
            rows.SelectedIndex = count - 1;
            Assert.False(viewer.FollowLatest);
            Assert.Same(initial[^1], viewer.SelectedEntry);
            viewer.Refresh();
            Assert.Same(initial[^1], viewer.SelectedEntry);

            rows.SelectedIndex = count - 2;
            var selected = viewer.SelectedEntry;
            journal.Add(Entry(count + 1));
            viewer.Refresh();
            Assert.Same(selected, viewer.SelectedEntry);
            Assert.Equal(count - 1, rows.SelectedIndex);
            CheckViewport(count - 1);
            journal.Add(Entry(count + 2));
            viewer.Refresh();
            Assert.Equal(0, rows.SelectedIndex);
            Assert.Equal("Record 100002", viewer.SelectedEntry!.Summary);
            Assert.Equal("Record 1", initial[^1].Summary);

            viewer.FollowLatest = true;
            journal.Add(Entry(count + 3));
            viewer.Refresh();
            Assert.Same(journal.Snapshot()[0], viewer.SelectedEntry);
            CheckViewport(0);
        }
        finally
        {
            window.Close();
        }
    }
}
