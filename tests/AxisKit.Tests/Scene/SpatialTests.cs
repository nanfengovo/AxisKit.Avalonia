using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.VisualTree;
using AxisKit.Avalonia.Scene;
using AxisKit.Core.Scene;

namespace AxisKit.Tests.Scene;

public sealed class SpatialTests
{
    [Fact]
    public void LayerVisibilityDoesNotMutateTheSourceOrExposeAmbiguousAnchors()
    {
        var source = SceneSamples.Workshop(.35);
        Assert.Same(source, source.WithLayers(SceneLayers.All));
        var filtered = source.WithLayers(SceneLayers.Route);
        Assert.Empty(filtered.Markers);
        Assert.True(Assert.Single(filtered.Paths).Highlighted);
        Assert.DoesNotContain(source.WithLayers(SceneLayers.Network).Paths, path => path.Highlighted);
        Assert.NotEmpty(source.Markers);
        Assert.Null(filtered.Resolve(source.Markers[0].Target));
        var vehicle = source.Vehicles[0];
        Assert.Equal(vehicle.Position, filtered.Resolve(vehicle.Target)?.Position);
        var duplicate = source with { Vehicles = [vehicle, vehicle] };
        Assert.Null(duplicate.Resolve(vehicle.Target));
    }

    [Fact]
    public void AlternativePreservesHostDataAndTheSignOfTheTimeDifference()
    {
        ScenePoint[] points = [new(0, 1), new(3, 2)];
        var duration = TimeSpan.FromSeconds(40);
        var prediction = new GhostPathLayer(points, duration, TimeSpan.FromSeconds(26));
        points[0] = new(double.NaN, 0);
        Assert.Equal(new ScenePoint(0, 1), prediction.Points[0]);
        Assert.Equal(TimeSpan.FromSeconds(-14), prediction.DurationDelta);
        Assert.Throws<ArgumentException>(() => new GhostPathLayer(points, duration, duration));
        Assert.Throws<ArgumentException>(() => new GhostPathLayer([default], duration, duration));
        Assert.Throws<ArgumentOutOfRangeException>(() => new GhostPathLayer([default, new(1, 1)], -duration, duration));
    }

    private static void WithHud(Action<SceneHud, Window> test)
    {
        var hud = new SceneHud
        {
            Scene = SceneSamples.Workshop(.35),
            Prediction = new GhostPathLayer([new(-4, 0), new(4, 0)], TimeSpan.FromSeconds(84), TimeSpan.FromSeconds(68))
        };
        var window = new Window { Content = hud, Width = 780, Height = 420 };
        window.Show();
        try { test(hud, window); }
        finally { window.Close(); }
    }

    private static void Click(Window window, string name)
    {
        window.UpdateLayout();
        var target = window.GetVisualDescendants().OfType<Button>().Single(button => button.Name == name);
        var point = target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), window)!.Value;
        window.MouseMove(point);
        window.MouseDown(point, MouseButton.Left);
        window.MouseUp(point, MouseButton.Left);
        window.UpdateLayout();
    }

    [AvaloniaFact]
    public void GizmoSwitchesToTrueElevationsThenRestoresTheInitialProjection()
    {
        WithHud((hud, window) =>
        {
            var view = hud.Viewport;
            Point Project(double x, double y, double z = 0) => view.Project(new(x, y, z))!.Value;
            var start = Project(1, 0);
            Click(window, "AxisZ");
            Assert.Equal(Project(1, 0).Y, Project(1, 0, 2).Y, 7);
            Click(window, "AxisY");
            Assert.Equal(Project(1, 0), Project(1, 1));
            Assert.True(Project(0, 0, 1).Y < Project(0, 0).Y);
            Click(window, "AxisX");
            Assert.Equal(Project(0, 0).X, Project(1, 0).X, 7);
            Assert.True(Project(0, 1).X > Project(0, 0).X);
            Click(window, "Reset");
            Assert.Equal(start, Project(1, 0));
        });
    }

    [AvaloniaFact]
    public void TopViewRelocatesGroundLabelsAwayFromTheTimeEstimate()
    {
        WithHud((hud, window) =>
        {
            var view = hud.Viewport;
            view.TopView();
            var marker = hud.Scene!.Markers[0];
            var anchor = view.Project(marker.Position)!.Value;
            var badge = hud.FindControl<Border>("Estimate")!;
            badge.Width = anchor.X + 42;
            badge.Height = view.Bounds.Height - anchor.Y - 21;
            window.UpdateLayout();
            using (var context = new DrawingGroup().Open()) view.Render(context);
            var covered = anchor + new Vector(0, 17);
            Assert.True(badge.Bounds.Contains(covered));
            Assert.Null(view.PickAt(covered));
            // Depending on the font metrics the text fits on the left or above the marker.
            Assert.Contains(Enumerable.Range(16, 32), d =>
                view.PickAt(anchor - new Vector(d, 0)) == marker.Target ||
                view.PickAt(anchor - new Vector(0, d)) == marker.Target);
            hud.Layers &= ~SceneLayers.Prediction;
            window.UpdateLayout();
            using (var context = new DrawingGroup().Open()) view.Render(context);
            Assert.Equal(marker.Target, view.PickAt(covered));
        });
    }

    [AvaloniaFact]
    public void AnchorTracksMotionAndCameraAndOnlyExplicitMentionsAreForwarded()
    {
        WithHud((hud, window) =>
        {
            var inspector = hud.GetVisualDescendants().OfType<SpatialAnchorPopover>().Single();
            var mentions = new List<SceneMentionEventArgs>();
            hud.MentionRequested += (_, args) => mentions.Add(args);
            hud.Viewport.SelectedTarget = hud.Scene!.Vehicles.Single().Target;
            window.UpdateLayout();
            Assert.True(inspector.IsEffectivelyVisible);
            var left = Canvas.GetLeft(inspector);
            hud.Scene = SceneSamples.Workshop(.5);
            Assert.NotEqual(left, Canvas.GetLeft(inspector));
            var top = Canvas.GetTop(inspector);
            hud.Viewport.FrontView();
            Assert.NotEqual(top, Canvas.GetTop(inspector));
            Assert.Empty(mentions);
            Click(window, "Mention");
            Assert.Equal(hud.Scene.Vehicles.Single().Position, Assert.Single(mentions).Position);
            Click(window, "Dismiss");
            Assert.Null(hud.Viewport.SelectedTarget);
            Assert.False(inspector.IsEffectivelyVisible);
        });
    }

    [AvaloniaFact]
    public void HiddenLayersCannotBePickedAndPreviewDoesNotInterceptTheRoute()
    {
        WithHud((hud, window) =>
        {
            var view = hud.Viewport;
            view.TopView();
            var center = view.Project(default)!.Value;
            SceneTarget? Pick()
            {
                using var context = new DrawingGroup().Open();
                view.Render(context);
                return view.PickAt(center);
            }
            var route = new SceneTarget(SceneObjectKind.Path, "route");
            Assert.Equal(route, Pick());
            view.SelectedTarget = route;
            Click(window, "RouteToggle");
            Assert.False(hud.Layers.HasFlag(SceneLayers.Route));
            Assert.Null(view.SelectedTarget);
            Assert.Null(Pick());
            Click(window, "PredictionToggle");
            Assert.False(hud.Layers.HasFlag(SceneLayers.Prediction));
            Click(window, "NetworkToggle");
            Click(window, "MarkersToggle");
            Assert.Equal(SceneLayers.None, hud.Layers);
            Assert.Equal(center, view.Project(default));
        });
    }
}
