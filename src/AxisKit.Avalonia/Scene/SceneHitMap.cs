using Avalonia;
using AxisKit.Core.Scene;

namespace AxisKit.Avalonia.Scene;

/// <summary>Pick what was actually drawn, including labels and visible faces, in reverse paint order.</summary>
internal sealed class SceneHitMap
{
    private readonly List<Region> _regions = [];
    private readonly record struct Region(SceneTarget? Target, Point A, Point B, Point C, Point D, double Radius);

    public void Segment(SceneTarget target, Point start, Point end, double tolerance) =>
        _regions.Add(new(target, start, end, default, default, tolerance));

    public void Face(SceneTarget? target, ReadOnlySpan<Point> points) =>
        _regions.Add(new(target, points[0], points[1], points[2], points[^1], 0));

    public void Label(SceneTarget target, Rect rect) =>
        _regions.Add(new(target, rect.TopLeft, rect.TopRight, rect.BottomRight, rect.BottomLeft, 0));

    public SceneTarget? Find(Point position)
    {
        SceneTarget? nearest = null;
        var distance = double.PositiveInfinity;
        for (var i = _regions.Count - 1; i >= 0; i--)
        {
            var region = _regions[i];
            if (region.Radius > 0)
            {
                Vector delta = region.B - region.A;
                Vector offset = position - region.A;
                var squared = Vector.Dot(delta, delta);
                var t = squared == 0 ? 0 : Math.Clamp(Vector.Dot(offset, delta) / squared, 0, 1);
                // Labels and visible faces are exact. Among overlapping touch radii, prefer the
                // nearest marker, then the nearest path. Equal distances retain paint order.
                if (nearest?.Kind == SceneObjectKind.Marker && region.Target?.Kind == SceneObjectKind.Path)
                    continue;
                var d = (offset - delta * t).Length;
                if (d <= region.Radius && d < distance)
                {
                    distance = d;
                    nearest = region.Target;
                }
            }
            else
            {
                var a = Cross(region.A, region.B);
                var b = Cross(region.B, region.C);
                var c = Cross(region.C, region.D);
                var d = Cross(region.D, region.A);
                if ((a >= 0 && b >= 0 && c >= 0 && d >= 0) || (a <= 0 && b <= 0 && c <= 0 && d <= 0))
                    return region.Target;
            }
        }
        return nearest;

        double Cross(Point a, Point b) => (b.X - a.X) * (position.Y - a.Y) - (b.Y - a.Y) * (position.X - a.X);
    }
}
