using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using AxisKit.Avalonia.Scene;
using AxisKit.Core.Scene;

namespace AxisKit.Tests.Scene;

public sealed class SceneSelectionTests
{
    [Fact]
    public void StableIdsAreScopedByKindAndAmbiguousOrUnnamedTargetsAreIgnored()
    {
        var scene = new SceneFrame(
            [new("duplicate", new(-1, 0)), new("duplicate", new(1, 0)), new("入口", default) { Id = "entry" }],
            [new([new(0, 0), new(1, 1)])], [new(default, 1, 1, 2)],
            [new("entry", default), new("", new(1, 0))]);
        Assert.Equal([new SceneTarget(SceneObjectKind.Vehicle, "entry"), new(SceneObjectKind.Marker, "entry")],
            scene.GetTargets());
    }

    [AvaloniaFact]
    public void PickingUsesTheVisibleLayerAndInvalidatesOnFrameChange()
    {
        var frame = new SceneFrame(
            [new("point", default)], [new([new(-4, 0), new(4, 0)]) { Id = "road" }],
            [new(default, 2, 1, 1) { Id = "box" }], [new("V", default)]);
        var view = new SceneViewport { Scene = frame };
        var size = new Size(640, 360);
        view.Measure(size);
        view.Arrange(new Rect(size));
        view.TopView();
        SceneTarget? Center()
        {
            using var context = new DrawingGroup().Open();
            view.Render(context);
            return view.PickAt(new Point(320, 180));
        }
        Assert.Equal(SceneObjectKind.Vehicle, Center()?.Kind);
        view.Scene = frame with { Vehicles = [] };
        Assert.Null(view.PickAt(new Point(320, 180)));
        Assert.Equal(SceneObjectKind.Box, Center()?.Kind);
        view.Scene = frame with { Vehicles = [], Boxes = [] };
        Assert.Equal(SceneObjectKind.Marker, Center()?.Kind);
        view.Scene = frame with { Vehicles = [], Boxes = [], Markers = [] };
        Assert.Equal(SceneObjectKind.Path, Center()?.Kind);
        Assert.Null(view.PickAt(new Point(-4, 12)));
    }

    [AvaloniaFact]
    public void SuggestionsNeverPickOrActivateAndOrbitDoesNotBecomeAClick()
    {
        var target = new SceneTarget(SceneObjectKind.Vehicle, "V-01");
        var view = new SceneViewport { Scene = SceneSamples.Workshop(.5) };
        var window = new Window { Width = 640, Height = 360, Content = view };
        var picked = new List<SceneTarget?>();
        var activated = new List<SceneTarget>();
        view.TargetPicked += (_, e) => picked.Add(e.Target);
        view.TargetActivated += (_, e) => activated.Add(e.Target);
        window.Show();
        try
        {
            void Key(PhysicalKey key)
            {
                window.KeyPressQwerty(key, RawInputModifiers.None);
                window.KeyReleaseQwerty(key, RawInputModifiers.None);
            }
            view.SuggestedTarget = target;
            Assert.True(view.Focus());
            Key(PhysicalKey.Enter);
            Assert.Empty(activated);
            Assert.Empty(picked);
            Key(PhysicalKey.PageDown);
            Assert.Equal(target, Assert.Single(picked));
            Key(PhysicalKey.Enter);
            Assert.Equal(target, Assert.Single(activated));
            Key(PhysicalKey.Escape);
            Assert.Null(view.SelectedTarget);
            Assert.Equal(target, view.SuggestedTarget);
            view.TopView();
            using (var context = new DrawingGroup().Open())
                view.Render(context);
            var center = view.Bounds.Center;
            window.MouseDown(center, MouseButton.Left);
            window.MouseUp(center, MouseButton.Left);
            Assert.Equal(target, view.SelectedTarget);
            window.MouseDown(center, MouseButton.Left);
            window.MouseMove(center + new Vector(30, 30), RawInputModifiers.LeftMouseButton);
            window.MouseUp(center, MouseButton.Left);
            Assert.Equal(3, picked.Count);
            view.Scene = view.Scene! with { Vehicles = [] };
            Assert.Null(view.SelectedTarget);
            Key(PhysicalKey.Enter);
            Assert.Single(activated);
        }
        finally
        {
            window.Close();
        }
    }
}
