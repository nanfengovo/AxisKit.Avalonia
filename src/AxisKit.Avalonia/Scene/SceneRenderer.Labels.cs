using System.Globalization;
using Avalonia;
using Avalonia.Media;

namespace AxisKit.Avalonia.Scene;

internal sealed partial class SceneRenderer
{
    private void DrawLabels()
    {
        var occupied = new List<Rect>();
        var viewport = new Rect(_size);
        foreach (var vehicle in _frame.Vehicles.Where(v => v.Position.IsFinite && double.IsFinite(v.Heading)))
        {
            var top = vehicle.Position.Offset(0, 0, vehicle.Loaded ? 1.2 : .62);
            var anchor = Project(top) - new Vector(0, _camera.Scale * _camera.Foreshortening * .55);
            Label(vehicle.Label, anchor, true, true);
        }

        foreach (var marker in _frame.Markers.Where(m => m.Position.IsFinite).OrderByDescending(m => m.Highlighted))
            Label(marker.Label, Project(marker.Position), marker.Highlighted, false);

        void Label(string text, Point anchor, bool emphasized, bool above)
        {
            if (occupied.Count >= 64 || !viewport.Contains(anchor) || string.IsNullOrWhiteSpace(text))
                return;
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
