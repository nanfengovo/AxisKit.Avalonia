using Avalonia;
using Avalonia.Media;
using AxisKit.Core.Scene;

namespace AxisKit.Avalonia.Scene;

internal sealed partial class SceneRenderer
{
    private void DrawFocus(SceneTarget? target, Pen pen, double margin)
    {
        if (target is null)
            return;
        switch (target.Kind)
        {
            case SceneObjectKind.Vehicle when _frame.Vehicles.FirstOrDefault(v => v.Target == target) is { } v:
                var top = Project(v.Position.Offset(0, 0, v.Loaded ? 1.2 : .62));
                var bottom = Project(v.Position);
                var radius = _camera.Scale * .94 + margin + 3;
                _context.DrawEllipse(null, pen, top + (bottom - top) / 2,
                    radius, radius * _camera.Foreshortening + (bottom.Y - top.Y) / 2 + 3);
                break;
            case SceneObjectKind.Marker when _frame.Markers.FirstOrDefault(m => m.Target == target) is { } m:
                _context.DrawEllipse(null, pen, Project(m.Position), 10 + margin, 10 + margin);
                break;
            case SceneObjectKind.Box when _frame.Boxes.FirstOrDefault(b => b.Target == target) is { } b:
                var p = b.Position.Offset(0, 0, b.Height);
                var x = b.Width / 2 + margin / _camera.Scale;
                var y = b.Depth / 2 + margin / _camera.Scale;
                var corners = new[] { p.Offset(-x, -y), p.Offset(x, -y), p.Offset(x, y), p.Offset(-x, y) };
                for (var i = 0; i < corners.Length; i++)
                    _context.DrawLine(pen, Project(corners[i]), Project(corners[(i + 1) % 4]));
                break;
            case SceneObjectKind.Path when _frame.Paths.FirstOrDefault(p => p.Target == target) is { } path:
                for (var i = 1; i < path.Points.Count; i++)
                {
                    var a = Project(path.Points[i - 1]);
                    var b = Project(path.Points[i]);
                    Vector delta = b - a;
                    if (delta.Length < 1)
                        continue;
                    var offset = new Vector(-delta.Y, delta.X) * ((margin + 2) / delta.Length);
                    _context.DrawLine(pen, a + offset, b + offset);
                    _context.DrawLine(pen, a - offset, b - offset);
                }
                break;
        }
    }
}
