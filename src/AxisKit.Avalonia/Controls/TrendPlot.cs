using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Styling;

namespace AxisKit.Avalonia.Controls;

/// <summary>
/// Plots evenly spaced samples in index order. Replace Values to publish a new snapshot.
/// NaN and infinity mark gaps. An empty sequence renders a dash.
/// </summary>
public sealed class TrendPlot : Control
{
    public static readonly StyledProperty<IReadOnlyList<double>> ValuesProperty =
        AvaloniaProperty.Register<TrendPlot, IReadOnlyList<double>>(nameof(Values), Array.Empty<double>());

    public static readonly StyledProperty<string> UnitProperty =
        AvaloniaProperty.Register<TrendPlot, string>(nameof(Unit), "");

    static TrendPlot()
    {
        AffectsRender<TrendPlot>(ValuesProperty, UnitProperty);
        ClipToBoundsProperty.OverrideDefaultValue<TrendPlot>(true);
    }

    public TrendPlot() => ActualThemeVariantChanged += (_, _) => InvalidateVisual();

    public IReadOnlyList<double> Values
    {
        get => GetValue(ValuesProperty);
        set => SetValue(ValuesProperty, value);
    }

    public string Unit
    {
        get => GetValue(UnitProperty);
        set => SetValue(UnitProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize) =>
        new(Math.Min(320, availableSize.Width), Math.Min(144, availableSize.Height));

    private IBrush Resolve(string key, IBrush light, IBrush dark) =>
        this.TryFindResource(key, ActualThemeVariant, out var value) && value is IBrush brush
            ? brush : ActualThemeVariant == ThemeVariant.Dark ? dark : light;

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        var width = Bounds.Width;
        var height = Bounds.Height;
        if (width < 10 || height < 10)
            return;

        var data = Values ?? Array.Empty<double>();
        var accent = Resolve("AxisInfo", Brushes.SteelBlue, Brushes.LightSkyBlue);
        var muted = Resolve("AxisMuted", Brushes.SlateGray, Brushes.LightGray);
        var grid = new Pen(Resolve("AxisStroke", Brushes.Gainsboro, Brushes.DarkSlateGray));
        FormattedText Label(string text) => new(text, CultureInfo.CurrentCulture, FlowDirection.LeftToRight,
            Typeface.Default, 11, muted);

        var low = 0d;
        var high = 0d;
        var last = -1;
        for (var i = 0; i < data.Count; i++)
        {
            if (!double.IsFinite(data[i]))
                continue;
            low = Math.Min(low, data[i]);
            high = Math.Max(high, data[i]);
            last = i;
        }

        if (last < 0)
        {
            var empty = Label("—");
            context.DrawText(empty, new Point((width - empty.Width) / 2, (height - empty.Height) / 2));
            return;
        }

        // Scale first so even a range from -double.MaxValue to +double.MaxValue is representable.
        if (low == high)
            high = 1;
        var divisor = Math.Max(Math.Abs(low), high);
        var min = low / divisor;
        var max = high / divisor;
        var intervals = Math.Clamp((int)(height / 42), 1, 4);
        var labels = new FormattedText[intervals + 1];
        for (var i = 0; i <= intervals; i++)
        {
            var fraction = (double)i / intervals;
            var tick = (max * (1 - fraction) + min * fraction) * divisor;
            var suffix = i == 0 && !string.IsNullOrWhiteSpace(Unit) ? $" {Unit}" : "";
            labels[i] = Label($"{tick:G4}{suffix}");
        }

        var gutter = 8 + labels.Max(l => l.Width);
        var axes = height >= 64 && gutter < width * .45;
        var area = axes ? new Rect(gutter, 10, width - gutter - 6, height - 34)
                        : new Rect(4, 4, width - 8, height - 8);
        double X(int i) => data.Count == 1 ? area.Center.X : area.X + area.Width * i / (data.Count - 1);
        double Y(double value) => area.Y + area.Height * (max - value / divisor) / (max - min);

        if (axes)
        {
            for (var i = 0; i <= intervals; i++)
            {
                var y = area.Y + area.Height * i / intervals;
                var label = labels[i];
                context.DrawLine(grid, new Point(area.X, y), new Point(area.Right, y));
                context.DrawText(label, new Point(gutter - label.Width - 8, y - label.Height / 2));
            }

            var ticks = Math.Min(data.Count, Math.Clamp((int)(area.Width / 75), 1, 6));
            for (var i = 0; i < ticks; i++)
            {
                var index = ticks == 1 ? data.Count - 1 : (int)Math.Round((double)i * (data.Count - 1) / (ticks - 1));
                var label = Label($"#{index + 1}");
                var x = Math.Min(X(index) - label.Width / 2, width - label.Width);
                context.DrawText(label, new Point(Math.Max(0, x), area.Bottom + 6));
            }
        }

        var line = new StreamGeometry();
        var fill = new StreamGeometry();
        using (var stroke = line.Open())
        using (var shade = fill.Open())
        {
            for (var i = 0; i <= last; i++)
            {
                if (!double.IsFinite(data[i]))
                    continue;
                var point = new Point(X(i), Y(data[i]));
                var start = i == 0 || !double.IsFinite(data[i - 1]);
                var end = i == last || !double.IsFinite(data[i + 1]);
                if (start && end)
                {
                    context.DrawEllipse(accent, null, point, 2.75, 2.75);
                    continue;
                }

                if (start)
                {
                    stroke.BeginFigure(point, false);
                    shade.BeginFigure(new Point(point.X, Y(0)), true);
                }
                else
                {
                    stroke.LineTo(point);
                }

                shade.LineTo(point);
                if (end)
                {
                    stroke.EndFigure(false);
                    shade.LineTo(new Point(point.X, Y(0)));
                    shade.EndFigure(true);
                }
            }
        }

        using (context.PushOpacity(.12))
            context.DrawGeometry(accent, null, fill);
        context.DrawGeometry(null, new Pen(accent, 2, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), line);
        context.DrawEllipse(accent, null, new Point(X(last), Y(data[last])), 3.25, 3.25);
    }
}
