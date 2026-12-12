using System.Globalization;
using Avalonia;
using Avalonia.Media;
using AxisKit.Core.Scene;

namespace AxisKit.Avalonia.Scene;

internal sealed partial class SceneRenderer
{
    private const int MaxLabels = 64;
    private const int Cell = 14;
    private readonly Dictionary<(int X, int Y), Point> _markerCenters = [];
    private readonly List<Rect> _occupied = [];

    private int Priority(SceneTarget target) => target == _selected ? 2 : target == _suggested ? 1 : 0;

    private void DrawLabels()
    {
        var viewport = new Rect(_size);
        // Keep label hit areas away from vehicle silhouettes, including unnamed vehicles.
        foreach (var item in _vehicles)
            _occupied.Add(item.Bounds.Inflate(2));

        var markers = new List<(SceneMarker Model, Point Anchor)>();
        foreach (var marker in _frame.Markers.Where(m => m.Position.IsFinite)
                     .OrderByDescending(m => Priority(m.Target)).ThenByDescending(m => m.Highlighted))
        {
            var anchor = Project(marker.Position);
            if (viewport.Contains(anchor) && _markerCenters.TryAdd(((int)(anchor.X / Cell), (int)(anchor.Y / Cell)), anchor))
                markers.Add((marker, anchor));
        }

        var count = 0;
        foreach (var (vehicle, bounds) in _vehicles.OrderByDescending(v => Priority(v.Model.Target)))
        {
            if (viewport.Intersects(bounds) && !string.IsNullOrWhiteSpace(vehicle.Label)
                && VehicleLabel(vehicle, bounds) && ++count == MaxLabels)
                return;
        }

        // The vehicle badge can float above static geometry. A ground label must stay off it.
        _occupied.AddRange(_boxes);
        foreach (var (marker, anchor) in markers)
        {
            if (!string.IsNullOrWhiteSpace(marker.Label) && MarkerLabel(marker, anchor) && ++count == MaxLabels)
                return;
        }
    }

    private FormattedText Caption(string text, IBrush ink, double size, FontWeight weight) =>
        new(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
            new Typeface(FontFamily.Default, weight: weight), size, ink)
        {
            MaxTextWidth = Math.Min(150, _size.Width),
            MaxLineCount = 1,
            Trimming = TextTrimming.CharacterEllipsis
        };

    private bool Available(Rect rect)
    {
        if (!new Rect(_size).Contains(rect))
            return false;
        foreach (var area in _occupied)
            if (area.Intersects(rect))
                return false;
        // Check only nearby cells so a dense map does not require an all-pairs scan.
        var padded = rect.Inflate(7);
        for (var x = (int)(padded.Left / Cell); x <= (int)(padded.Right / Cell); x++)
        for (var y = (int)(padded.Top / Cell); y <= (int)(padded.Bottom / Cell); y++)
            if (_markerCenters.TryGetValue((x, y), out var point) && padded.Contains(point))
                return false;
        return true;
    }

    private bool VehicleLabel(SceneVehicle vehicle, Rect bounds)
    {
        var text = Caption(vehicle.Label, Brushes.White, 11.5, FontWeight.SemiBold);
        var width = text.Width + 27;
        var height = text.Height + 6;
        var roof = Project(vehicle.Position.Offset(0, 0, vehicle.Loaded ? 1.2 : .62));
        var x = roof.X;
        var top = bounds.Top - 13 - height;
        var offset = width * .58;
        Span<Point> candidates =
        [
            new(x, top), new(x - offset, top - 5), new(x + offset, top - 5),
            new(x, top - height - 5), new(x, bounds.Bottom + 13),
            new(bounds.Left - width / 2 - 10, bounds.Center.Y - height / 2),
            new(bounds.Right + width / 2 + 10, bounds.Center.Y - height / 2)
        ];
        foreach (var candidate in candidates)
        {
            var rect = new Rect(candidate.X - width / 2, candidate.Y, width, height);
            if (!Available(rect))
                continue;
            // Attach the line to the projected roof, not the empty corner of a rotated bounding box.
            var start = rect.Top >= bounds.Bottom ? Project(vehicle.Position) : roof;
            var end = new Point(Math.Clamp(start.X, rect.Left + 5, rect.Right - 5),
                Math.Clamp(start.Y, rect.Top, rect.Bottom));
            var lineBounds = new Rect(start, end).Normalize().Inflate(1);
            if (_occupied.Any(r => !r.Contains(start) && r.Intersects(lineBounds)))
                continue;
            _occupied.Add(lineBounds);
            _occupied.Add(rect.Inflate(3));
            Hits.Label(vehicle.Target, rect);
            _context.DrawLine(new Pen(_palette.TextOutline, 2), start, end);
            _context.DrawLine(new Pen(_palette.Lead, 1), start, end);
            _context.DrawRectangle(_palette.Badge, new Pen(_palette.BadgeEdge, .8), rect, 5, 5);
            _context.DrawEllipse(vehicle.Loaded ? _palette.Loaded : Brushes.White, null,
                new Point(rect.Left + 10, rect.Center.Y), 3, 3);
            _context.DrawText(text, rect.TopLeft + new Vector(18, 3));
            return true;
        }
        return false;
    }

    private bool MarkerLabel(SceneMarker marker, Point anchor)
    {
        var target = marker.Target;
        var emphasis = marker.Highlighted || Priority(target) != 0;
        var text = Caption(marker.Label, _palette.TextOutline, 10.5, emphasis ? FontWeight.SemiBold : FontWeight.Medium);
        var width = text.Width + 4;
        var height = text.Height + 2;
        var padding = Priority(target) == 0 ? 10 : 17;
        var obstacle = new Rect(anchor.X - padding, anchor.Y - padding, padding * 2, padding * 2);
        foreach (var vehicle in _vehicles)
            if (vehicle.Bounds.Contains(anchor))
                obstacle = obstacle.Union(vehicle.Bounds.Inflate(4));

        var below = new Point(anchor.X, obstacle.Bottom + height / 2);
        var above = new Point(anchor.X, obstacle.Top - height / 2);
        var left = new Point(obstacle.Left - width / 2, anchor.Y);
        var right = new Point(obstacle.Right + width / 2, anchor.Y);
        var outward = anchor.X < _size.Width / 2 ? left : right;
        var inward = anchor.X < _size.Width / 2 ? right : left;
        Span<Point> candidates = [below, outward, above, inward];
        foreach (var center in candidates)
        {
            var rect = new Rect(center.X - width / 2, center.Y - height / 2, width, height);
            if (!Available(rect))
                continue;
            _occupied.Add(rect.Inflate(3));
            Hits.Label(target, rect);
            var origin = rect.TopLeft + new Vector(2, 1);
            // Outline only the glyphs so the map remains visible between and around the letters.
            _context.DrawText(text, origin + new Vector(-1, 0));
            _context.DrawText(text, origin + new Vector(1, 0));
            _context.DrawText(text, origin + new Vector(0, -1));
            _context.DrawText(text, origin + new Vector(0, 1));
            text.SetForegroundBrush(emphasis ? _palette.Text : _palette.MarkerText);
            _context.DrawText(text, origin);
            return true;
        }
        return false;
    }
}
