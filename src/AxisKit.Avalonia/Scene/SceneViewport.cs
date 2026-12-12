using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Styling;
using AxisKit.Core.Scene;

namespace AxisKit.Avalonia.Scene;

/// <summary>Orbit by dragging or with arrow keys. Use the wheel or +/- to zoom, Home to fit and T for plan view.</summary>
public sealed partial class SceneViewport : Control
{
    public static readonly StyledProperty<SceneFrame?> SceneProperty =
        AvaloniaProperty.Register<SceneViewport, SceneFrame?>(nameof(Scene));

    private double _yaw = Math.PI / 8;
    private double _pitch = Math.PI / 5;
    private double _zoom = 1;
    private Point? _previous;

    static SceneViewport()
    {
        AffectsRender<SceneViewport>(SceneProperty, SelectedTargetProperty, SuggestedTargetProperty);
        FocusableProperty.OverrideDefaultValue<SceneViewport>(true);
        ClipToBoundsProperty.OverrideDefaultValue<SceneViewport>(true);
    }

    public SceneViewport() => ActualThemeVariantChanged += (_, _) => InvalidateVisual();

    public SceneFrame? Scene
    {
        get => GetValue(SceneProperty);
        set => SetValue(SceneProperty, value);
    }

    public void ResetView() => SetView(Math.PI / 8, Math.PI / 5, 1);

    public void TopView() => SetView(0, Math.PI / 2, 1);

    public void ZoomBy(double factor)
    {
        if (!double.IsFinite(factor) || factor <= 0)
            throw new ArgumentOutOfRangeException(nameof(factor));
        SetView(_yaw, _pitch, _zoom * factor);
    }

    private void SetView(double yaw, double pitch, double zoom)
    {
        _hits = null;
        _yaw = yaw % Math.Tau;
        _pitch = Math.Clamp(pitch, Math.PI / 12, Math.PI / 2);
        _zoom = Math.Clamp(zoom, 0.45, 5);
        InvalidateVisual();
    }

    public override void Render(DrawingContext context)
    {
        base.Render(context);
        if (Bounds.Width < 1 || Bounds.Height < 1)
            return;
        var palette = ActualThemeVariant == ThemeVariant.Dark ? ScenePalette.Dark : ScenePalette.Light;
        context.FillRectangle(palette.Canvas, new Rect(Bounds.Size));
        if (Scene is { } frame)
        {
            var renderer = new SceneRenderer(context, Bounds.Size, palette, _yaw, _pitch, _zoom,
                frame, Known(SelectedTarget), Known(SuggestedTarget));
            renderer.Draw();
            _hits = renderer.Hits;
        }
    }

    protected override void OnPointerPressed(PointerPressedEventArgs e)
    {
        base.OnPointerPressed(e);
        if (!e.GetCurrentPoint(this).Properties.IsLeftButtonPressed)
            return;
        Focus();
        e.Pointer.Capture(this);
        _press = _previous = e.GetPosition(this);
        e.Handled = true;
    }

    protected override void OnPointerMoved(PointerEventArgs e)
    {
        base.OnPointerMoved(e);
        if (e.Pointer.Captured != this || _previous is not { } last)
            return;
        var position = e.GetPosition(this);
        if (_press is { } origin && ((Vector)(position - origin)).Length < 5)
            return;
        _press = null;
        var delta = position - last;
        _previous = position;
        SetView(_yaw + delta.X * 0.008, _pitch - delta.Y * 0.008, _zoom);
        e.Handled = true;
    }

    protected override void OnPointerReleased(PointerReleasedEventArgs e)
    {
        base.OnPointerReleased(e);
        if (e.Pointer.Captured != this)
            return;
        var position = e.GetPosition(this);
        var clicked = _press is { } origin && ((Vector)(position - origin)).Length < 5;
        e.Pointer.Capture(null);
        if (clicked && _hits is not null)
            Pick(PickAt(position));
        e.Handled = true;
    }

    protected override void OnPointerCaptureLost(PointerCaptureLostEventArgs e)
    {
        _press = _previous = null;
        base.OnPointerCaptureLost(e);
    }

    protected override void OnPointerWheelChanged(PointerWheelEventArgs e)
    {
        base.OnPointerWheelChanged(e);
        if (e.Delta.Y == 0)
            return;
        ZoomBy(Math.Pow(1.16, Math.Clamp(e.Delta.Y, -8, 8)));
        e.Handled = true;
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        const double step = Math.PI / 24;
        switch (e.Key)
        {
            case Key.Left: SetView(_yaw - step, _pitch, _zoom); break;
            case Key.Right: SetView(_yaw + step, _pitch, _zoom); break;
            case Key.Up: SetView(_yaw, _pitch + step, _zoom); break;
            case Key.Down: SetView(_yaw, _pitch - step, _zoom); break;
            case Key.PageUp: Cycle(-1); break;
            case Key.PageDown: Cycle(1); break;
            case Key.Enter: Activate(); break;
            case Key.Escape: Pick(null); break;
            case Key.Home: ResetView(); break;
            case Key.T: TopView(); break;
            case Key.Add:
            case Key.OemPlus: ZoomBy(1.16); break;
            case Key.Subtract:
            case Key.OemMinus: ZoomBy(1 / 1.16); break;
            default: return;
        }

        e.Handled = true;
    }
}
