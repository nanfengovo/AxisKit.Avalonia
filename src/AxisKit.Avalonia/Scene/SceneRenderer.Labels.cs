using System.Globalization;
using Avalonia;
using Avalonia.Media;
using AxisKit.Core.Scene;

namespace AxisKit.Avalonia.Scene;

internal sealed partial class SceneRenderer
{
    private void DrawLabels()
    {
        var occupied = new List<Rect>();
        var viewport = new Rect(_size);
        var labels = new List<(SceneTarget Target, string Text, Point Anchor, bool Emphasized, bool Above)>();
        foreach (var vehicle in _frame.Vehicles.Where(v => v.Position.IsFinite && double.IsFinite(v.Heading)))
        {
            var top = vehicle.Position.Offset(0, 0, vehicle.Loaded ? 1.2 : .62);
            var anchor = Project(top) - new Vector(0, _camera.Scale * _camera.Foreshortening * .55);
            labels.Add((vehicle.Target, vehicle.Label, anchor, true, true));
        }

        foreach (var marker in _frame.Markers.Where(m => m.Position.IsFinite).OrderByDescending(m => m.Highlighted))
            labels.Add((marker.Target, marker.Label, Project(marker.Position), marker.Highlighted, false));

        foreach (var label in labels.OrderByDescending(l => l.Target == _selected ? 2 : l.Target == _suggested ? 1 : 0))
        {
            if (occupied.Count == 64)
                break;
            Label(label.Target, label.Text, label.Anchor, label.Emphasized, label.Above);
        }

        void Label(SceneTarget target, string text, Point anchor, bool emphasized, bool above)
        {
            if (occupied.Count >= 64 || !viewport.Contains(anchor) || string.IsNullOrWhiteSpace(text))
                return;
            emphasized |= target == _selected;
            var caption = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                new Typeface(FontFamily.Default, weight: FontWeight.SemiBold), 11.5,
                emphasized ? Brushes.White : _palette.Text)
            {
                MaxTextWidth = Math.Min(150, _size.Width),
                MaxLineCount = 1,
                Trimming = TextTrimming.CharacterEllipsis
            };
            var width = caption.Width + 13;
            var height = caption.Height + 6;
            for (var i = 0; i < 2; i++)
            {
                var y = (above == (i == 0)) ? anchor.Y - height - 12 : anchor.Y + 12;
                var rect = new Rect(anchor.X - width / 2, y, width, height);
                if (!viewport.Contains(rect) || occupied.Any(r => r.Intersects(rect)))
                    continue;
                occupied.Add(rect.Inflate(3));
                Hits.Label(target, rect);
                var edge = new Pen(emphasized ? _palette.Badge : _palette.Track);
                _context.DrawLine(edge, anchor + new Vector(0, y < anchor.Y ? -6 : 6),
                    new Point(anchor.X, y < anchor.Y ? rect.Bottom : rect.Top));
                _context.DrawRectangle(emphasized ? _palette.Badge : _palette.Slab.Top, edge, rect, 4, 4);
                _context.DrawText(caption, rect.TopLeft + new Vector(6.5, 3));
                return;
            }
        }
    }
}
