using Avalonia;
using Avalonia.Media;
using AxisKit.Core.Scene;

namespace AxisKit.Avalonia.Scene;

internal sealed partial class SceneRenderer
{
    private readonly DrawingContext _context;
    private readonly Size _size;
    private readonly ScenePalette _palette;
    private readonly SceneFrame _frame;
    private readonly SceneCamera _camera;
    private readonly ScenePoint _min;
    private readonly ScenePoint _max;
    private readonly SceneTarget? _selected;
    private readonly SceneTarget? _suggested;
    public SceneHitMap Hits { get; } = new();

    public SceneRenderer(DrawingContext context, Size size, ScenePalette palette, SceneCamera camera,
        ScenePoint min, ScenePoint max, SceneFrame frame, SceneTarget? selected, SceneTarget? suggested)
    {
        _context = context;
        _size = size;
        _palette = palette;
        _frame = frame;
        _selected = selected;
        _suggested = suggested;
        (_min, _max) = (min, max);
        _camera = camera;
    }

    internal static (ScenePoint Min, ScenePoint Max) WorldBounds(SceneFrame frame)
    {
        var minX = double.PositiveInfinity;
        var minY = double.PositiveInfinity;
        var maxX = double.NegativeInfinity;
        var maxY = double.NegativeInfinity;
        var minZ = 0d;
        var maxZ = 1d;

        void Include(ScenePoint p)
        {
            if (!p.IsFinite)
                return;
            minX = Math.Min(minX, p.X);
            minY = Math.Min(minY, p.Y);
            maxX = Math.Max(maxX, p.X);
            maxY = Math.Max(maxY, p.Y);
            minZ = Math.Min(minZ, p.Z);
            maxZ = Math.Max(maxZ, p.Z);
        }

        foreach (var point in frame.Paths.SelectMany(x => x.Points))
            Include(point);
        foreach (var marker in frame.Markers)
            Include(marker.Position);
        foreach (var box in frame.Boxes.Where(x => x.IsValid))
        {
            Include(box.Position.Offset(-box.Width / 2, -box.Depth / 2));
            Include(box.Position.Offset(box.Width / 2, box.Depth / 2, box.Height));
        }
        foreach (var vehicle in frame.Vehicles)
            Include(vehicle.Position.Offset(0, 0, 1.25));

        if (double.IsInfinity(minX))
            return (new(-4, -3), new(4, 3, 1));
        var margin = Math.Max(1, Math.Max(maxX - minX, maxY - minY) * 0.055);
        return (new(minX - margin, minY - margin, minZ), new(maxX + margin, maxY + margin, maxZ));
    }

    private Point Project(ScenePoint point)
    {
        var p = _camera.Project(point);
        return new(p.X, p.Y);
    }

    public void Draw(GhostPathLayer? prediction, double phase, ReadOnlySpan<Rect> overlays)
    {
        foreach (var area in overlays)
            if (area.Width > 0 && area.Height > 0) _occupied.Add(area.Inflate(4));
        DrawFloor();
        DrawPaths();
        if (prediction is not null)
            DrawPrediction(prediction, phase);
        DrawSolids();
        DrawFocus(_suggested, new Pen(_palette.Suggested, 2.25, DashStyle.Dash), 6);
        DrawFocus(_selected, new Pen(_palette.Selection, 2), 2);
        DrawLabels();
    }

    private void DrawPrediction(GhostPathLayer prediction, double phase)
    {
        // One continuous stroke preserves dash spacing around bends. No entry in the hit map.
        var geometry = new StreamGeometry();
        using (var path = geometry.Open())
        {
            path.BeginFigure(Project(prediction.Points[0]), false);
            for (var i = 1; i < prediction.Points.Count; i++)
                path.LineTo(Project(prediction.Points[i]));
            path.EndFigure(false);
        }
        _context.DrawGeometry(null, new Pen(_palette.TextOutline, 5, lineJoin: PenLineJoin.Round), geometry);
        _context.DrawGeometry(null, new Pen(_palette.Suggested, 3, new DashStyle([2.5, 2], -phase),
            PenLineCap.Round, PenLineJoin.Round), geometry);
    }

    private void DrawFloor()
    {
        var width = _max.X - _min.X;
        var depth = _max.Y - _min.Y;
        var thickness = Math.Max(width, depth) * .018;
        var center = _min.Offset(width / 2, depth / 2, -thickness);
        Cuboid(center, width, depth, thickness, _palette.Slab);
        var grid = new Pen(_palette.Grid, .8);
        var interval = Math.Pow(2, Math.Ceiling(Math.Log2(Math.Max(width, depth) / 20)));
        var stepX = width / Math.Ceiling(width / interval);
        var stepY = depth / Math.Ceiling(depth / interval);
        for (var i = 1; i * stepX < width; i++)
            _context.DrawLine(grid, Project(_min.Offset(i * stepX, 0)), Project(_min.Offset(i * stepX, depth)));
        for (var i = 1; i * stepY < depth; i++)
            _context.DrawLine(grid, Project(_min.Offset(0, i * stepY)), Project(_min.Offset(width, i * stepY)));
    }

    private void DrawPaths()
    {
        var lineWidth = Math.Clamp(_camera.Scale * .27, 3, 16);
        var track = new Pen(_palette.Path, lineWidth, lineCap: PenLineCap.Round);
        var trace = new Pen(_palette.Track, 1, DashStyle.Dash);
        var active = new Pen(_palette.Highlight, Math.Clamp(lineWidth * .32, 2, 4), lineCap: PenLineCap.Round);
        foreach (var path in _frame.Paths.OrderBy(p => p.Highlighted))
        {
            var target = path.Target;
            for (var i = 1; i < path.Points.Count; i++)
            {
                if (!path.Points[i - 1].IsFinite || !path.Points[i].IsFinite)
                    continue;
                var start = Project(path.Points[i - 1]);
                var end = Project(path.Points[i]);
                _context.DrawLine(track, start, end);
                if (target is not null)
                    Hits.Segment(target, start, end, Math.Max(7, lineWidth / 2));
                _context.DrawLine(path.Highlighted ? active : trace, start, end);
                if (path.Highlighted)
                    _context.DrawEllipse(_palette.Highlight, null, end, active.Thickness, active.Thickness);
            }
        }

        foreach (var marker in _frame.Markers.Where(m => m.Position.IsFinite))
        {
            var color = marker.Highlighted ? _palette.Highlight : _palette.Track;
            var center = Project(marker.Position);
            var radius = marker.Highlighted ? 7 : 5;
            Hits.Segment(marker.Target, center, center, 11);
            _context.DrawEllipse(_palette.Slab.Top, new Pen(color, 2), center, radius, radius);
            _context.DrawEllipse(color, null, center, radius - 3, radius - 3);
        }
    }
}
