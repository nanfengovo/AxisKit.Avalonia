using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Themes.Fluent;
using AxisKit.Avalonia.Controls;
using AxisKit.Core;

[assembly: AvaloniaTestApplication(typeof(AxisKit.Tests.AppHost))]

namespace AxisKit.Tests;

public static class AppHost
{
    public static AppBuilder BuildAvaloniaApp() => AppBuilder.Configure<TestApp>()
        .UseHeadless(new AvaloniaHeadlessPlatformOptions());
}

public sealed class TestApp : Application
{
    public override void Initialize()
    {
        Styles.Add(new FluentTheme());
        Styles.Add(new StyleInclude(new Uri("avares://AxisKit.Avalonia/"))
        {
            Source = new Uri("avares://AxisKit.Avalonia/Themes/AxisTheme.axaml")
        });
    }
}

public class Components
{
    private static TraceEntry Entry(string id, Tone tone = Tone.Info) =>
        new(DateTimeOffset.UnixEpoch, "A", "Started", "Details", tone, id);

    [Fact]
    public void JournalEvictsOldestAndFiltersNewSnapshot()
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new TraceJournal(0));
        var journal = new TraceJournal(2);
        journal.Add(Entry("A1"));
        var initial = journal.Snapshot();
        journal.Add(Entry("A2"));
        journal.Add(Entry("B3", Tone.Warning));
        Assert.Equal("A1", initial.Single().Correlation);
        Assert.Equal("B3", journal.Snapshot().First().Correlation);
        Assert.Equal("A2", journal.Snapshot(" a2 ", Tone.Info).Single().Correlation);
        Assert.Empty(journal.Snapshot("a2", Tone.Error));
    }

    [AvaloniaFact]
    public void ViewerKeepsSelectionUntilEviction()
    {
        var journal = new TraceJournal(2);
        var viewer = new TraceViewer { Journal = journal };
        var window = new Window { Content = viewer, Width = 900, Height = 300 };
        window.Show();
        journal.Add(Entry("1"));
        viewer.Refresh();
        journal.Add(Entry("2"));
        viewer.Refresh();
        Assert.Equal("1", viewer.SelectedEntry?.Correlation);
        journal.Add(Entry("3"));
        viewer.Refresh();
        Assert.Equal("3", viewer.SelectedEntry?.Correlation);
        viewer.FollowLatest = true;
        journal.Add(Entry("4"));
        viewer.Refresh();
        Assert.Equal("4", viewer.SelectedEntry?.Correlation);
        window.Close();
    }
}
