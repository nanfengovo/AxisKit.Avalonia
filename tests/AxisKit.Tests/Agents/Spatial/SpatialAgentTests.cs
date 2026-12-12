using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using AxisKit.Avalonia.Agents;
using AxisKit.Avalonia.Controls;
using AxisKit.Avalonia.Forms;
using AxisKit.Core.Agents.Spatial;
using AxisKit.Core.Scene;

namespace AxisKit.Tests.Agents.Spatial;

public sealed class SpatialAgentTests
{
    private static void Click(Button button) => button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
    private static ActionButton Find(Control root, string title) =>
        root.GetVisualDescendants().OfType<ActionButton>().Single(b => Equals(b.Content, title));

    [AvaloniaFact]
    public void ClearingContextWhileVisibleDropsReferencesAndAnnotations()
    {
        var frame = SceneSamples.Workshop();
        var context = new SpatialContext(frame);
        context.Annotate(frame.Vehicles[0].Target, "old");
        var chat = new SpatialConversation { Context = context };
        var notes = new SceneAnnotation { Context = context };
        var window = new Window { Content = new StackPanel { Children = { chat, notes } } };
        window.Show();
        try
        {
            Assert.NotEmpty(chat.Chat.Composer.Entities);
            chat.Context = null;
            notes.Context = null;
            Assert.Empty(chat.Chat.Composer.Entities);
            Assert.Null(notes.Viewport.Scene);
            Assert.DoesNotContain(notes.GetVisualDescendants().OfType<TextBlock>(), t => t.Text?.Contains("old") == true);
        }
        finally { window.Close(); }
    }

    [Fact]
    public void TypedAnnotationsSurviveMovementWithoutBindingToDuplicateOrReusedLabels()
    {
        var frame = SceneSamples.Workshop();
        var target = frame.Vehicles[0].Target;
        var context = new SpatialContext(frame);
        Assert.True(context.Select(target));
        var note = context.Annotate(target, " first ");
        var snapshot = context.Notes;
        Assert.True(context.Edit(note.Id, "second"));
        Assert.Equal("first", Assert.Single(snapshot).Text);
        Assert.True(context.Resolve(note.Id, true));
        Assert.True(Assert.Single(context.Notes).Resolved);
        Assert.Throws<ArgumentException>(() => context.Annotate(target, " "));
        Assert.Throws<ArgumentOutOfRangeException>(() => context.Edit(note.Id, new string('x', 513)));

        context.Update(SceneSamples.Workshop(.8));
        Assert.Equal(target, context.Selection);
        Assert.Equal("second", Assert.Single(context.Notes).Text);
        context.Update(frame with
        {
            Vehicles = [frame.Vehicles[0], frame.Vehicles[0]],
            Markers = [new("V-01", default)]
        });
        Assert.Null(context.Anchor);
        Assert.False(context.Reference(target));
        Assert.False(context.Select(target));
        Assert.True(context.Select(new(SceneObjectKind.Marker, "V-01")));
        Assert.NotEqual(context.Selection, Assert.Single(context.Notes).Target);
        Assert.True(context.Remove(note.Id));
        Assert.False(context.Remove(note.Id));
    }

    private static ScenarioComparison Pair()
    {
        SceneFrame Sample(TimeSpan t) => SceneSamples.Workshop(t.TotalSeconds / 10);
        return new(new ScenarioTrack("A", TimeSpan.FromSeconds(10), Sample),
            new ScenarioTrack("B", TimeSpan.FromSeconds(5), t => SceneSamples.Workshop(t.TotalSeconds / 5)));
    }

    [Fact]
    public void SynchronizedPlaybackUsesElapsedTimeAndHoldsTheShorterFinalFrame()
    {
        var model = Pair();
        Assert.Equal(TimeSpan.FromSeconds(-5), model.Difference);
        model.Play();
        model.SetSpeed(2);
        model.Advance(TimeSpan.FromSeconds(3));
        Assert.Equal(TimeSpan.FromSeconds(6), model.Position);
        Assert.Equal(SceneSamples.Workshop(.6).Vehicles[0], model.Left.Vehicles[0]);
        Assert.Equal(SceneSamples.Workshop(1).Vehicles[0], model.Right.Vehicles[0]);
        model.Pause();
        model.Advance(TimeSpan.FromSeconds(1));
        Assert.Equal(TimeSpan.FromSeconds(6), model.Position);
        model.Play();
        model.Advance(TimeSpan.MaxValue);
        Assert.False(model.IsPlaying);
        Assert.Equal(model.Duration, model.Position);
        model.Play();
        Assert.Equal(TimeSpan.Zero, model.Position);
        Assert.Throws<ArgumentOutOfRangeException>(() => model.SetSpeed(double.NaN));
        Assert.Throws<ArgumentOutOfRangeException>(() => model.Advance(TimeSpan.FromTicks(-1)));
    }

    [Fact]
    public void FailedSampleDoesNotCommitHalfAPair()
    {
        var model = new ScenarioComparison(Pair().Baseline, new ScenarioTrack("B", TimeSpan.FromSeconds(10),
            t => t == TimeSpan.Zero ? SceneSamples.Workshop() : throw new InvalidOperationException()));
        var initial = model.Left;
        Assert.Throws<InvalidOperationException>(() => model.Seek(TimeSpan.FromSeconds(4)));
        Assert.Same(initial, model.Left);
        Assert.Equal(TimeSpan.Zero, model.Position);
    }

    [AvaloniaFact]
    public void PinsTrackTheCameraAndEditorChangesOnlyTheChosenNote()
    {
        var context = new SpatialContext(SceneSamples.Workshop());
        var target = context.Frame.Vehicles[0].Target;
        context.Select(target);
        var first = context.Annotate(target, "one");
        var control = new SceneAnnotation { Context = context };
        var window = new Window { Width = 620, Height = 490, Content = control };
        window.Show();
        try
        {
            var pin = Find(control, "01");
            var before = Canvas.GetLeft(pin);
            Assert.True(double.IsFinite(before));
            control.Viewport.SideView();
            window.UpdateLayout();
            Assert.NotEqual(before, Canvas.GetLeft(pin));
            control.Viewport.ResetView();
            var input = control.GetVisualDescendants().OfType<Input>().Single();
            input.Text = "two";
            Click(Find(control, "添加"));
            window.UpdateLayout();
            Assert.Equal(2, context.Notes.Count);
            Assert.True(context.Resolve(first.Id, true));
            window.UpdateLayout();
            Assert.DoesNotContain(control.GetVisualDescendants().OfType<ActionButton>(), b => Equals(b.Content, "01"));
            Assert.True(Find(control, "02").IsVisible);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void PropertyLinksAndPicksShareSelectionButOnlyReferencesEnterTheDraft()
    {
        var context = new SpatialContext(SceneSamples.Workshop());
        var vehicle = context.Frame.Vehicles[0].Target;
        var exit = context.Frame.Markers[^1].Target;
        context.SetDetails(vehicle, [new("速度", "1")], [new("终点", exit)]);
        context.Select(vehicle);
        var chat = new SpatialConversation { Context = context };
        var inspector = new EntityInspector { Context = context };
        var scene = new SceneAnnotation { Context = context, Height = 350, MentionOnPick = true };
        var window = new Window { Width = 620, Height = 930, Content = new StackPanel { Children = { scene, inspector, chat } } };
        window.Show();
        try
        {
            Assert.Empty(chat.Chat.Composer.Mentions);
            Click(Find(inspector, "终点 · B · 03"));
            window.UpdateLayout();
            Assert.Equal(exit, scene.Viewport.SelectedTarget);
            Assert.Empty(chat.Chat.Composer.Mentions);
            Click(Find(inspector, "@ 加入对话"));
            Assert.Equal(SpatialContext.Key(exit), Assert.Single(chat.Chat.Composer.Mentions).Id);
            scene.Viewport.Focus();
            window.KeyPressQwerty(PhysicalKey.PageDown, RawInputModifiers.None);
            Assert.Equal(2, chat.Chat.Composer.Mentions.Count);
            context.Update(context.Frame with { Markers = [], Paths = [] });
            Assert.Empty(chat.Chat.Composer.Mentions);
            Assert.Null(context.Selection);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void CompareLinksCameraAndSelectionAndRestoresTheInitialTime()
    {
        var model = Pair();
        var compare = new ScenarioCompare { Model = model };
        var window = new Window { Width = 900, Height = 450, Content = compare };
        window.Show();
        try
        {
            compare.BaselineView.TopView();
            var point = new ScenePoint(4, 2, 3);
            var projected = compare.CandidateView.Project(point);
            compare.CandidateView.TopView();
            Assert.Equal(projected, compare.CandidateView.Project(point));
            compare.BaselineView.Focus();
            window.KeyPressQwerty(PhysicalKey.PageDown, RawInputModifiers.None);
            Assert.Equal(compare.BaselineView.SelectedTarget, compare.CandidateView.SelectedTarget);
            Assert.NotNull(compare.CandidateView.SelectedTarget);
            Click(Find(compare, "播放"));
            Assert.True(model.IsPlaying);
            model.Advance(TimeSpan.FromSeconds(2));
            Click(Find(compare, "复位"));
            Assert.False(model.IsPlaying);
            Assert.Equal(TimeSpan.Zero, model.Position);
        }
        finally { window.Close(); }
    }
}
