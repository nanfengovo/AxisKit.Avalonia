using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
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

    public static readonly StyledProperty<bool> SmoothProperty =
        AvaloniaProperty.Register<TrendPlot, bool>(nameof(Smooth), true);
    public static readonly DirectProperty<TrendPlot, int> HoveredIndexProperty =
        AvaloniaProperty.RegisterDirect<TrendPlot, int>(nameof(HoveredIndex), chart => chart.HoveredIndex);

    public bool Smooth { get => GetValue(SmoothProperty); set => SetValue(SmoothProperty, value); }
    public int HoveredIndex => _hoveredIndex;
    private int _hoveredIndex = -1;
    private Rect _plotArea;

    static TrendPlot()
    {
        AffectsRender<TrendPlot>(ValuesProperty, UnitProperty, SmoothProperty, HoveredIndexProperty);
        FocusableProperty.OverrideDefaultValue<TrendPlot>(true);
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

    private void Inspect(int index) =>
        SetAndRaise(HoveredIndexProperty, ref _hoveredIndex, index);

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ValuesProperty) Inspect(-1);
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        var point = e.GetPosition(this);
        if (Values is not { Count: > 0 } values || _plotArea.Width <= 0 || !_plotArea.Contains(point))
        {
            Inspect(-1);
            return;
        }
        var index = (int)Math.Round((values.Count - 1) * ((point.X - _plotArea.X) / _plotArea.Width));
        Inspect(double.IsFinite(values[index]) ? index : -1);
    }

    protected override void OnPointerExited(PointerEventArgs e)
    {
        base.OnPointerExited(e);
        Inspect(-1);
    }

    protected override void OnLostFocus(RoutedEventArgs e)
    {
        base.OnLostFocus(e);
        Inspect(-1);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Handled || e.KeyModifiers != KeyModifiers.None || Values is not { Count: > 0 } values)
            return;
        if (e.Key == Key.Escape) { Inspect(-1); e.Handled = true; return; }
        if (e.Key is not (Key.Home or Key.End or Key.Left or Key.Right)) return;
        var step = e.Key is Key.Home or Key.Right ? 1 : -1;
        var start = e.Key is Key.Home or Key.End || HoveredIndex < 0
            ? step == 1 ? 0 : values.Count - 1 : HoveredIndex + step;
        for (var i = start; (uint)i < (uint)values.Count; i += step)
        {
            if (!double.IsFinite(values[i])) continue;
            Inspect(i);
            break;
        }
        e.Handled = true;
    }

    protected override Size MeasureOverride(Size availableSize) =>
        new(Math.Min(320, availableSize.Width), Math.Min(144, availableSize.Height));

    private IBrush Resolve(string key, IBrush light, IBrush dark) =>
        this.TryFindResource(key, ActualThemeVariant, out var value) && value is IBrush brush
            ? brush : ActualThemeVariant == ThemeVariant.Dark ? dark : light;

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        _plotArea = default;
        context.DrawRectangle(Brushes.Transparent, null, new Rect(Bounds.Size));
        var width = Bounds.Width;
        var height = Bounds.Height;
        if (width < 10 || height < 10)
            return;

        var data = Values ?? Array.Empty<double>();
        var accent = Resolve("AxisInfo", Brushes.Black, Brushes.White);
        var muted = Resolve("AxisMuted", Brushes.DimGray, Brushes.LightGray);
        var grid = new Pen(Resolve("AxisStroke", Brushes.Gainsboro, Brushes.DimGray));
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
        _plotArea = area;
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

        // Work in screen coordinates to keep extreme sample values finite. Harmonic
        // tangents flatten at extrema and never bridge missing samples.
        double Slope(int i)
        {
            if (i == 0 || i == last || !double.IsFinite(data[i - 1]) || !double.IsFinite(data[i + 1]))
                return 0;
            var left = Y(data[i]) - Y(data[i - 1]);
            var right = Y(data[i + 1]) - Y(data[i]);
            return left * right > 0 ? 2 * left * right / (left + right) : 0;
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
                    shade.LineTo(point);
                }
                else if (Smooth)
                {
                    var spacing = (point.X - X(i - 1)) / 3;
                    var a = new Point(X(i - 1) + spacing, Y(data[i - 1]) + Slope(i - 1) / 3);
                    var b = new Point(point.X - spacing, point.Y - Slope(i) / 3);
                    stroke.CubicBezierTo(a, b, point);
                    shade.CubicBezierTo(a, b, point);
                }
                else
                {
                    stroke.LineTo(point);
                    shade.LineTo(point);
                }

                if (end)
                {
                    stroke.EndFigure(false);
                    shade.LineTo(new Point(point.X, Y(0)));
                    shade.EndFigure(true);
                }
            }
        }

        var color = accent is ISolidColorBrush solid ? solid.Color : Colors.SlateGray;
        var gradient = new LinearGradientBrush
        {
            StartPoint = new RelativePoint(.5, 0, RelativeUnit.Relative),
            EndPoint = new RelativePoint(.5, 1, RelativeUnit.Relative),
            GradientStops =
            {
                new GradientStop(Color.FromArgb(57, color.R, color.G, color.B), 0),
                new GradientStop(Color.FromArgb(4, color.R, color.G, color.B), 1)
            }
        };
        context.DrawGeometry(gradient, null, fill);
        context.DrawGeometry(null, new Pen(accent, 2, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round), line);
        context.DrawEllipse(accent, null, new Point(X(last), Y(data[last])), 3.25, 3.25);

        var indexAtPointer = HoveredIndex;
        if ((uint)indexAtPointer >= (uint)data.Count || !double.IsFinite(data[indexAtPointer])) return;
        var value = data[indexAtPointer];
        var cursor = new Point(X(indexAtPointer), Y(value));
        var guide = new Pen(muted, 1, DashStyle.Dash);
        using (context.PushOpacity(.62))
        {
            context.DrawLine(guide, new Point(area.X, cursor.Y), new Point(area.Right, cursor.Y));
            context.DrawLine(guide, new Point(cursor.X, area.Y), new Point(cursor.X, area.Bottom));
        }
        var panel = Resolve("AxisPanel", Brushes.White, Brushes.Black);
        context.DrawEllipse(panel, new Pen(accent, 2), cursor, 4, 4);
        var tip = new FormattedText($"#{indexAtPointer + 1}    {value:G6} {Unit}".TrimEnd(),
            CultureInfo.CurrentCulture, FlowDirection.LeftToRight, Typeface.Default, 12,
            Resolve("AxisText", Brushes.Black, Brushes.White));
        var w = tip.Width + 20;
        var h = tip.Height + 12;
        if (w > width || h > height) return;
        var left = cursor.X + 12 + w <= width ? cursor.X + 12 : cursor.X - w - 12;
        var top = cursor.Y - 10 - h >= 0 ? cursor.Y - 10 - h : cursor.Y + 10;
        var box = new Rect(Math.Clamp(left, 0, width - w), Math.Clamp(top, 0, height - h), w, h);
        context.DrawRectangle(panel, grid, box, 6, 6);
        context.DrawText(tip, new Point(box.X + 10, box.Y + 6));
    }
}
