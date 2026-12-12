using Avalonia;
using Avalonia.Media;
using AxisKit.Core.Scene;

namespace AxisKit.Avalonia.Scene;

internal sealed partial class SceneRenderer
{
    private SceneTarget? _solid;
    private bool _pickingSolids;
    private readonly List<(SceneVehicle Model, Rect Bounds)> _vehicles = [];
    private readonly List<Rect> _boxes = [];
    private Rect? _solidBounds;

    private void Polygon(IBrush fill, ReadOnlySpan<Point> points)
    {
        // Top faces collapse to lines in orthographic elevations.
        if (_camera.Foreshortening == 0 && points[0].Y == points[1].Y && points[0].Y == points[2].Y)
            return;
        if (_pickingSolids)
        {
            Hits.Face(_solid, points);
            // Derive label clearance from the rendered geometry, including cargo and orientation.
            var bounds = _solidBounds ?? new Rect(points[0], points[0]);
            foreach (var point in points)
                bounds = new Rect(new Point(Math.Min(bounds.Left, point.X), Math.Min(bounds.Top, point.Y)),
                    new Point(Math.Max(bounds.Right, point.X), Math.Max(bounds.Bottom, point.Y)));
            _solidBounds = bounds;
        }

        var geometry = new StreamGeometry();
        using (var path = geometry.Open())
        {
            path.BeginFigure(points[0], true);
            for (var i = 1; i < points.Length; i++)
                path.LineTo(points[i]);
            path.EndFigure(true);
        }

        _context.DrawGeometry(fill, null, geometry);
    }

    private void Cuboid(ScenePoint position, double width, double depth, double height,
        Material material, double heading = 0)
    {
        var (sin, cos) = Math.SinCos(heading);
        Point Corner(double x, double y) => Project(position.Offset(
            (width * x * cos - depth * y * sin) / 2, (depth * y * cos + width * x * sin) / 2));

        Span<Point> corners = [Corner(-1, -1), Corner(1, -1), Corner(1, 1), Corner(-1, 1)];
        var rise = Project(position.Offset(0, 0, height)) - Project(position);
        for (var i = 0; i < 4; i++)
        {
            var a = corners[i];
            var b = corners[(i + 1) % 4];
            // An outward face is visible when its lower edge runs left to right.
            if (b.X > a.X && rise.Y < -0.01)
                Polygon(i % 2 == 0 ? material.Front : material.Side, [a, b, b + rise, a + rise]);
        }

        for (var i = 0; i < 4; i++)
            corners[i] += rise;
        Polygon(material.Top, corners);
    }

    private void DrawSolids()
    {
        var objects = new List<(double Depth, SceneBox? Box, SceneVehicle? Vehicle)>();
        foreach (var box in _frame.Boxes.Where(b => b.IsValid))
        {
            var p = box.Position;
            var w = box.Width / 2;
            var d = box.Depth / 2;
            Polygon(_palette.Shadow, [Project(p.Offset(-w, -d)), Project(p.Offset(w + .18, -d - .15)),
                Project(p.Offset(w + .18, d)), Project(p.Offset(-w, d))]);
            objects.Add((_camera.Project(p).Depth, box, null));
        }

        foreach (var vehicle in _frame.Vehicles.Where(v => v.Position.IsFinite && double.IsFinite(v.Heading)))
        {
            var center = Project(vehicle.Position);
            var radius = _camera.Scale * .98;
            _context.DrawEllipse(_palette.Shadow, null, center, radius * .85, radius * _camera.Foreshortening * .85);
            objects.Add((_camera.Project(vehicle.Position).Depth, null, vehicle));
        }

        _pickingSolids = true;
        foreach (var item in objects.OrderBy(x => x.Depth))
        {
            _solid = item.Box?.Target ?? item.Vehicle?.Target;
            _solidBounds = null;
            if (item.Box is { } box)
            {
                DrawBox(box);
                if (_solidBounds is { } bounds)
                    _boxes.Add(bounds);
            }
            else if (item.Vehicle is { } vehicle)
            {
                DrawVehicle(vehicle);
                if (_solidBounds is { } bounds)
                    _vehicles.Add((vehicle, bounds));
            }
        }
        _pickingSolids = false;
    }

    private void DrawBox(SceneBox box)
    {
        var (p, w, d, h, isRack) = box;
        if (!isRack || Math.Min(w, h) * _camera.Scale < 16)
        {
            Cuboid(p, w, d, h, _palette.Frame);
            Cuboid(p.Offset(0, 0, h), w * .9, d * .9, 0, _palette.Alloy);
            return;
        }

        // Build the shelves from the ground up. Draw the two exposed columns last.
        var columns = new[]
        {
            p.Offset(-.475 * w, -.45 * d), p.Offset(.475 * w, -.45 * d),
            p.Offset(.475 * w, .45 * d), p.Offset(-.475 * w, .45 * d)
        }.OrderBy(c => _camera.Project(c).Depth).ToArray();
        foreach (var post in columns.Take(2))
            Cuboid(post, w * .05, d * .1, h, _palette.Frame);

        for (var shelf = 0; shelf < 2; shelf++)
        {
            var basePoint = p.Offset(0, 0, shelf * h * .5);
            Cuboid(basePoint, w, d, h * .085, _palette.Frame);
            foreach (var side in new[] { -1, 1 })
            {
                var crate = basePoint.Offset(w * side * .22, 0, h * .085);
                Cuboid(crate, w * .38, d * .83, h * .37, side + shelf == 0 ? _palette.Freight : _palette.Alloy);
            }
        }

        foreach (var post in columns.Skip(2))
            Cuboid(post, w * .05, d * .1, h, _palette.Frame);
        Cuboid(p.Offset(0, 0, .94 * h), w, d, h * .06, _palette.Frame);
    }

    private void DrawVehicle(SceneVehicle vehicle)
    {
        var (_, position, heading, loaded) = vehicle;
        var (sin, cos) = Math.SinCos(heading);
        ScenePoint At(double x, double y, double z) =>
            position.Offset(x * cos - y * sin, x * sin + y * cos, z);
        Cuboid(At(0, 0, .04), 1.32, .96, .18, _palette.Chassis, heading);
        Cuboid(At(0, 0, .22), 1.52, 1, .26, _palette.Accent, heading);
        Cuboid(At(0, 0, .48), 1.46, .94, .08, _palette.Alloy, heading);
        Cuboid(At(-.12, 0, .56), 1.03, .82, .06, _palette.Chassis, heading);
        Cuboid(At(.56, 0, .56), .16, .54, .04, _palette.Accent, heading);
        if (loaded)
        {
            Cuboid(At(-.12, 0, .62), .92, .74, .57, _palette.Freight, heading);
            Cuboid(At(-.12, 0, 1.19), .1, .74, .01, _palette.Alloy, heading);
        }

        Polygon(_palette.Highlight, [Project(At(1.28, 0, .05)), Project(At(.93, .22, .05)),
            Project(At(.93, -.22, .05))]);
    }
}
