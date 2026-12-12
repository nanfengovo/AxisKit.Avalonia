using Avalonia;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using AxisKit.Avalonia.Scene;
using AxisKit.Core.Scene;

namespace AxisKit.Tests.Scene;

public sealed class SceneLabelTests
{
    private static DrawingGroup Draw(SceneViewport view)
    {
        var size = new Size(640, 360);
        view.Measure(size);
        view.Arrange(new Rect(size));
        view.TopView();
        var group = new DrawingGroup();
        using (var context = group.Open())
            view.Render(context);
        return group;
    }

    [AvaloniaFact]
    public void VehicleBadgesContainStatusDotsAndRemainPickableAboveTheBody()
    {
        var view = new SceneViewport
        {
            Scene = new SceneFrame([], [], [],
                [new("Empty", new(-2, 0)), new("Loaded", new(2, 0), Loaded: true)])
        };
        var colors = Draw(view).Children.OfType<GeometryDrawing>().Select(g => g.Brush)
            .OfType<ISolidColorBrush>().Select(brush => brush.Color);
        Assert.Single(colors, c => c == Colors.White);
        Assert.Single(colors, c => c == Color.Parse("#FFBD54"));

        // The two roofs are 2 units from center in a 6-unit fitted extent.
        var offset = 640 * .88 / 3;
        Assert.Contains(Enumerable.Range(70, 55), y => view.PickAt(new Point(320 - offset, y))?.Id == "Empty");
        Assert.Contains(Enumerable.Range(70, 55), y => view.PickAt(new Point(320 + offset, y))?.Id == "Loaded");
    }

    [AvaloniaFact]
    public void MarkerTextClearsTheParkedVehicleAndDoesNotUseAnOpaqueBadge()
    {
        var view = new SceneViewport
        {
            Scene = new SceneFrame([new("Place", default, true)], [], [], [new("V", default)])
        };
        var drawing = Draw(view);
        Assert.Equal(SceneObjectKind.Vehicle, view.PickAt(new Point(320, 180))?.Kind);
        Assert.Equal(SceneObjectKind.Vehicle, view.PickAt(new Point(320, 238))?.Kind);
        Assert.Contains(Enumerable.Range(266, 48), y => view.PickAt(new Point(320, y))?.Kind == SceneObjectKind.Marker);
        var badges = drawing.Children.OfType<GeometryDrawing>().Where(g =>
            g.Brush is ISolidColorBrush brush && brush.Color == Color.Parse("#282827"));
        Assert.Single(badges);
    }

    [AvaloniaFact]
    public void MarkerCaptionMovesAsideAndLeavesTheBoxBelowPickable()
    {
        var view = new SceneViewport
        {
            Scene = new SceneFrame([new("Place", default)],
                [new([new(-4, -2), new(4, 2)])],
                [new(new(0, -.45), 1, .35, 1) { Id = "Box" }], [])
        };
        Draw(view);
        // At 52.8 DIP per world unit, the box starts 14.52 DIP below the marker.
        Assert.Equal("Box", view.PickAt(new Point(320, 198))?.Id);
        Assert.Equal("Place", view.PickAt(new Point(340, 180))?.Id);
    }

    [AvaloniaFact]
    public void CrowdedMarkersPreferTheNearestHandleAndKeepOneSelectedCaption()
    {
        var view = new SceneViewport
        {
            Scene = new SceneFrame([new("Near", new(-.02, 0)), new("Far", new(.02, 0))],
                [new([new(-1, 0), new(1, 0)]) { Id = "path" }], [], []),
            SelectedTarget = new SceneTarget(SceneObjectKind.Marker, "Far")
        };
        Draw(view);
        Assert.Equal("Near", view.PickAt(new Point(317, 180))?.Id);
        Assert.Equal("Far", view.PickAt(new Point(323, 180))?.Id);
        Assert.Equal("path", view.PickAt(new Point(380, 180))?.Id);
        Assert.Equal("Far", view.PickAt(new Point(323, 202))?.Id);
    }
}
