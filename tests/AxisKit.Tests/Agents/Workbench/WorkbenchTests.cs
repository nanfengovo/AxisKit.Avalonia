using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AxisKit.Avalonia.Agents;
using AxisKit.Avalonia.Controls;
using AxisKit.Core.Agents.Collaboration;
using AxisKit.Core.Agents.Diagnostics;
using Gallery;

namespace AxisKit.Tests.Agents.Workbench;

public sealed class WorkbenchTests
{
    [Fact]
    public void ProfileSearchChecksSkillsAndAvailability()
    {
        var agent = AgentProfile.FromCard("atlas",
            """{"name":"Review","version":"1","description":"Display","skills":[{"name":"Compare","id":"diff"}]}""",
            AgentAvailability.Available);
        Assert.True(agent.Matches("DIFF", true));
        Assert.False((agent with { Availability = AgentAvailability.Busy }).Matches("atlas", true));
        Assert.Equal("atlas", agent.Skills[0].Source);
    }

    [Fact]
    public void ParentageAndTerminalStateCannotChangeDuringDelegation()
    {
        var log = new DelegationLog();
        var parent = new DelegatedTask("a", null, "studio", "Parent", DelegationState.Working, "", TimeSpan.Zero);
        var child = parent with { Id = "b", AgentId = "atlas", ParentId = "a" };
        Assert.Throws<ArgumentException>(() => log.Apply(child));
        log.Apply(parent);
        log.Apply(child);
        Assert.Equal(1, log.Depth("b"));
        Assert.Throws<InvalidOperationException>(() => log.Apply(child with { ParentId = null }));
        log.Apply(child with { State = DelegationState.Cancelled });
        Assert.Throws<InvalidOperationException>(() => log.Apply(child));
    }

    [Theory]
    [InlineData("a\nb\nc", "a\nx\nb\nc")]
    [InlineData("a\nb\nc", "a\nc")]
    [InlineData("a\nb\nc", "x\nb\ny")]
    public void DiffReconstructsBothDocuments(string before, string after)
    {
        var diff = ArtifactHistory.Compare(before, after).ToArray();
        Assert.Equal(before, string.Join("\n", diff.Where(e => e.Kind != EditKind.Insert).Select(e => e.Text)));
        Assert.Equal(after, string.Join("\n", diff.Where(e => e.Kind != EditKind.Remove).Select(e => e.Text)));
    }

    [Fact]
    public void ReplayPreservesPauseAndTimingAcrossEvictionAndSkipsNoTerminalState()
    {
        var recording = new RunRecording("thread", "run", 3);
        void Add(int second) => recording.Record(new(TimeSpan.FromSeconds(second), "step", second.ToString(), ""));
        Add(0); Add(1); Add(3);
        recording.Play();
        recording.Advance(TimeSpan.FromMilliseconds(500), 2);
        Assert.Equal(1, recording.Index);
        recording.Pause();
        Add(4);
        Assert.Equal("1", recording.Current?.Summary);
        recording.Advance(TimeSpan.FromSeconds(9));
        Assert.Equal(0, recording.Index);
        recording.Play();
        recording.Advance(TimeSpan.FromSeconds(3));
        Assert.Equal(PlaybackMode.Paused, recording.Mode);
        Assert.Equal("4", recording.Current?.Summary);
        recording.Follow();
        Add(5);
        Assert.Equal("5", recording.Current?.Summary);
        Assert.Throws<ArgumentOutOfRangeException>(() => Add(1));
        Assert.Throws<JsonException>(() => recording.Capture(TimeSpan.FromSeconds(6), """{"runId":"x","type":"RUN_ERROR"}""", ""));
    }

    [Fact]
    public void CacheHitsAreNotDoubleBilledAndHiddenSubtreesAreDiscarded()
    {
        var report = new TokenReport(1000, 200, 500, 700, 1024, new(2, 1, 3, "USD"));
        Assert.Equal(.0021m, report.Cost);
        Assert.Null(new TokenReport(10, 0, 0, 10, 512).Cost);
        Assert.Throws<ArgumentOutOfRangeException>(() => new TokenReport(1, 0, 2, 1, 512));
        var tree = new ContextNode("Scope", "secret", 13, true, new ContextNode("Private", "sensitive"));
        Assert.False(tree.Matches("secret"));
        Assert.Empty(tree.Children);
    }

    [Fact]
    public void PromptSubstitutionIsLiteralAndRevisionsRestoreOnlyTheTemplate()
    {
        var workspace = new PromptWorkspace { Template = "{{对象}} {{x}} {{对象}}" };
        workspace.Values["对象"] = "{{x}}";
        workspace.Save();
        Assert.Equal("x", Assert.Single(workspace.Render().Unresolved));
        workspace.Values["x"] = "$1";
        Assert.Equal("{{x}} $1 {{x}}", workspace.Render().Text);
        workspace.Template = "Draft";
        workspace.Save();
        workspace.Restore(1);
        Assert.Equal("{{x}} $1 {{x}}", workspace.Render().Text);
    }

    private static void Click(Control root, string text) => root.GetVisualDescendants()
        .OfType<ActionButton>().First(b => Equals(b.Content, text) && b.IsEffectivelyVisible)
        .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));

    [AvaloniaFact]
    public void DelegationUpdatesSelectedOutcomeAndEnablesDiff()
    {
        var window = new CatalogWindow();
        window.Show();
        try
        {
            window.Navigate("team");
            window.UpdateLayout();
            var timeline = window.GetVisualDescendants().OfType<DelegationTimeline>().Single();
            var viewer = window.GetVisualDescendants().OfType<ArtifactViewer>().Single();
            Click(window, "委派");
            window.UpdateLayout();
            Assert.Equal(DelegationState.InputRequired, timeline.SelectedTask?.State);
            Assert.Null(viewer.History);
            Click(timeline, "补充信息");
            window.UpdateLayout();
            Assert.Equal(DelegationState.Completed, timeline.SelectedTask?.State);
            Assert.Equal(1, viewer.RevisionIndex);
            viewer.ComparePrevious = true;
            Assert.Contains("27", viewer.GetVisualDescendants().OfType<SelectableTextBlock>().Single().Text);
            var picker = window.GetVisualDescendants().OfType<AgentSelector>().Single();
            picker.Query = "no-match";
            Dispatcher.UIThread.RunJobs();
            Assert.Null(picker.SelectedAgent);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ReplayControlsShareSelectionAndStopClockOnDetach()
    {
        var window = new CatalogWindow();
        window.Show();
        try
        {
            window.Navigate("diagnostics");
            window.UpdateLayout();
            var replay = window.GetVisualDescendants().OfType<EventReplay>().Single();
            var inspector = window.GetVisualDescendants().OfType<RunInspector>().Single();
            Assert.Same(inspector.Recording, replay.Recording);
            Click(replay, "下帧");
            Assert.Equal(3, inspector.Recording!.Index);
            Click(replay, "播放");
            window.Navigate("home");
            Assert.Equal(PlaybackMode.Paused, inspector.Recording.Mode);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void PromptEditorSendsOnlyResolvedText()
    {
        var workspace = new PromptWorkspace { Template = "{{key}}" };
        var editor = new PromptEditor { Workspace = workspace };
        var window = new Window { Content = editor, Width = 800, Height = 520 };
        window.Show();
        try
        {
            string? sent = null;
            editor.TestRequested += (_, text) => sent = text;
            Click(editor, "试运行");
            Assert.Null(sent);
            workspace.Values["key"] = "rendered";
            editor.Reload();
            Click(editor, "试运行");
            Assert.Equal("rendered", sent);
        }
        finally { window.Close(); }
    }
}
