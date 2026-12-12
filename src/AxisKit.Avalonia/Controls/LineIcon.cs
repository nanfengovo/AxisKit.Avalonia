using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;

namespace AxisKit.Avalonia.Controls;

public enum Glyph
{
    None, Plus, Close, Check, ArrowRight, Search, Refresh, Edit, Save, Sun, Moon, Code,
    Copy, Grid, Play, Stop, Cube, Pulse, Settings, Download, Menu, Send, Reset, Layers, Expand, Cursor, Table, Input, Chat, Compass, Panel, Spark, Bars, Clock, Bell, Route, List
}

/// <summary>Original 24-unit line glyphs. A local geometry may replace the built-in glyph.</summary>
public sealed class LineIcon : Control
{
    public static readonly StyledProperty<Glyph> NameKeyProperty =
        AvaloniaProperty.Register<LineIcon, Glyph>(nameof(NameKey));
    public static readonly StyledProperty<Geometry?> DataProperty =
        AvaloniaProperty.Register<LineIcon, Geometry?>(nameof(Data));
    public static readonly StyledProperty<IBrush?> ForegroundProperty =
        AvaloniaProperty.Register<LineIcon, IBrush?>(nameof(Foreground));
    public Glyph NameKey { get => GetValue(NameKeyProperty); set => SetValue(NameKeyProperty, value); }
    public Geometry? Data { get => GetValue(DataProperty); set => SetValue(DataProperty, value); }
    public IBrush? Foreground { get => GetValue(ForegroundProperty); set => SetValue(ForegroundProperty, value); }

    private static readonly string[] Paths =
    [
        "", "M12 4V20M4 12H20", "M5 5L19 19M5 19L19 5", "M4 12L9 17L20 6", "M3 12H21L14 5M21 12L14 19",
        "M16 16L21 21M18 10.5A7.5 7.5 0 1 1 3 10.5A7.5 7.5 0 1 1 18 10.5",
        "M20 4V10H14M20 10A8.4 8.4 0 1 0 19 17", "M4 16L17 3L21 7L8 20L3 21ZM14 6L18 10",
        "M3 3H17L21 7V21H3ZM7 3V9H16V3M7 21V14H17V21",
        "M16 12A4 4 0 1 1 8 12A4 4 0 1 1 16 12M12 2V4M12 20V22M2 12H4M20 12H22M5 5L6 6M18 18L19 19M5 19L6 18M18 6L19 5",
        "M20 15A9 9 0 1 1 9 3A9 9 0 0 0 20 15Z", "M7 6L2 12L7 18M17 6L22 12L17 18M14 3L10 21",
        "M8 8H21V21H8ZM4 16H3V3H16V4", "M3 3H10V10H3ZM14 3H21V10H14ZM3 14H10V21H3ZM14 14H21V21H14Z",
        "M6 3L21 12L6 21Z", "M5 5H19V19H5Z", "M12 2L21 7V17L12 22L3 17V7ZM3 7L12 12L21 7M12 12V22",
        "M2 12H6L10 3L14 21L18 12H22", "M4 6H9M13 6H20M4 12H14M18 12H20M4 18H6M10 18H20M9 4V8M16 10V14M8 16V20",
        "M12 3V16M7 11L12 16L17 11M3 16V21H21V16", "M3 6H21M3 12H21M3 18H21",
        "M3 4L22 12L3 20L6 12ZM6 12H22", "M3 3V9H9M3 9A9 9 0 1 1 4 17",
        "M12 2L22 7L12 12L2 7ZM2 12L12 17L22 12M2 17L12 22L22 17",
        "M14 3H21V10M21 3L12 12M10 5H4V20H19V14",
        "M4 3L20 10L13 13L10 20ZM13 13L21 21",
        "M3 4H21V20H3ZM3 9H21M3 14H21M11 9V20",
        "M9 4H15M12 4V20M9 20H15M8 7H3V17H8M16 7H21V17H16",
        "M4 4H20Q21 4 21 5V16Q21 17 20 17H10L4 21V17H3V5Q3 4 4 4ZM8 9H16M8 13H13",
        "M22 12A10 10 0 1 1 2 12A10 10 0 1 1 22 12M8 16L10 10L16 8L14 14Z",
        "M3 4H21V20H3ZM9 4V20M12 8H18",
        "M10 3Q11 11 18 12Q11 13 10 21Q9 13 2 12Q9 11 10 3ZM19 2V8M16 5H22",
        "M3 3V21H21M8 16V10M13 16V5M18 16V8",
        "M22 12A10 10 0 1 1 2 12A10 10 0 1 1 22 12M12 6V12L16 14",
        "M3 17Q6 14 6 9A6 6 0 0 1 18 9Q18 14 21 17ZM10 20Q12 23 14 20",
        "M7 5A2 2 0 1 1 3 5A2 2 0 1 1 7 5M7 5H16A3.5 3.5 0 0 1 16 12H8A3.5 3.5 0 0 0 8 19H17M21 19A2 2 0 1 1 17 19A2 2 0 1 1 21 19",
        "M3 5H5M9 5H21M3 12H5M9 12H21M3 19H5M9 19H21"
    ];
    private static readonly Geometry?[] Shapes = Paths.Select(p => p.Length == 0 ? null : StreamGeometry.Parse(p)).ToArray();

    static LineIcon()
    {
        AffectsRender<LineIcon>(NameKeyProperty, DataProperty, ForegroundProperty);
        WidthProperty.OverrideDefaultValue<LineIcon>(18);
        HeightProperty.OverrideDefaultValue<LineIcon>(18);
        IsHitTestVisibleProperty.OverrideDefaultValue<LineIcon>(false);
    }

    public override void Render(DrawingContext context)
    {
        var geometry = Data ?? (Enum.IsDefined(NameKey) ? Shapes[(int)NameKey] : null);
        if (geometry == null || Bounds.Width <= 0 || Bounds.Height <= 0) return;
        var pen = new Pen(Foreground ?? Brushes.SlateGray, 1.8, lineCap: PenLineCap.Round, lineJoin: PenLineJoin.Round);
        using var scale = context.PushTransform(Matrix.CreateScale(Bounds.Width / 24, Bounds.Height / 24));
        context.DrawGeometry(null, pen, geometry);
    }
}
