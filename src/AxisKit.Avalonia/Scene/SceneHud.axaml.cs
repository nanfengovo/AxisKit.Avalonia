using System.Diagnostics;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AxisKit.Avalonia.Controls;
using AxisKit.Core.Scene;

namespace AxisKit.Avalonia.Scene;

/// <summary>Opt-in controls around a viewport. The host owns scene snapshots and any proposed route.</summary>
public sealed partial class SceneHud : UserControl
{
    public static readonly StyledProperty<SceneFrame?> SceneProperty =
        AvaloniaProperty.Register<SceneHud, SceneFrame?>(nameof(Scene));
    public static readonly StyledProperty<SceneLayers> LayersProperty =
        AvaloniaProperty.Register<SceneHud, SceneLayers>(nameof(Layers), SceneLayers.All,
            defaultBindingMode: BindingMode.TwoWay);
    public static readonly StyledProperty<GhostPathLayer?> PredictionProperty =
        AvaloniaProperty.Register<SceneHud, GhostPathLayer?>(nameof(Prediction));
    public static readonly StyledProperty<bool> AnimatePredictionProperty =
        AvaloniaProperty.Register<SceneHud, bool>(nameof(AnimatePrediction), true);

    public SceneFrame? Scene { get => GetValue(SceneProperty); set => SetValue(SceneProperty, value); }
    public SceneLayers Layers { get => GetValue(LayersProperty); set => SetValue(LayersProperty, value); }
    public GhostPathLayer? Prediction { get => GetValue(PredictionProperty); set => SetValue(PredictionProperty, value); }
    public bool AnimatePrediction { get => GetValue(AnimatePredictionProperty); set => SetValue(AnimatePredictionProperty, value); }
    public SceneViewport Viewport => Surface;
    public event EventHandler<SceneMentionEventArgs>? MentionRequested;

    private readonly DispatcherTimer _animation = new() { Interval = TimeSpan.FromMilliseconds(50) };
    private readonly Stopwatch _elapsed = new();
    private bool _syncing;
    private SceneFrame? _inspectedFrame;
    private double Phase => _elapsed.Elapsed.TotalSeconds * 6 % 4.5;

    public SceneHud()
    {
        InitializeComponent();
        SetLayerButton(MarkersToggle, SceneLayers.Markers);
        SetLayerButton(NetworkToggle, SceneLayers.Network);
        SetLayerButton(RouteToggle, SceneLayers.Route);
        SetLayerButton(PredictionToggle, SceneLayers.Prediction);
        AxisX.Click += (_, _) => Surface.SideView();
        AxisY.Click += (_, _) => Surface.FrontView();
        AxisZ.Click += (_, _) => Surface.TopView();
        Reset.Click += (_, _) => Surface.ResetView();
        Surface.ViewChanged += (_, _) => UpdateOverlay();
        Surface.PropertyChanged += (_, change) =>
        {
            if (change.Property == SceneViewport.SelectedTargetProperty) UpdateAnchor();
        };
        Inspector.DismissRequested += (_, _) => ClearSelection();
        Inspector.MentionRequested += (_, args) => MentionRequested?.Invoke(this, args);
        _animation.Tick += (_, _) =>
        {
            if (IsEffectivelyVisible)
                Surface.ShowPrediction(Prediction, Phase);
        };
        AttachedToVisualTree += (_, _) => UpdateLayers();
        DetachedFromVisualTree += (_, _) => StopAnimation();
        LayoutUpdated += (_, _) => ReserveOverlays();
        UpdateLayers();
    }

    // Use the arranged rectangles, including the actual width of translated strings.
    // The inspector is a canvas child, so its origin also needs converting.
    private void ReserveOverlays()
    {
        Rect BoundsInView(Control item) =>
            item.IsEffectivelyVisible && item.TranslatePoint(default, Surface) is { } p
                ? new Rect(p, item.Bounds.Size) : default;
        Surface.SetOverlays([BoundsInView(LayersBar), BoundsInView(Gizmo),
            BoundsInView(Estimate), BoundsInView(Inspector)]);
    }

    private void SetLayerButton(ToggleButton button, SceneLayers layer)
    {
        button.IsCheckedChanged += (_, _) =>
        {
            if (!_syncing)
                SetCurrentValue(LayersProperty, button.IsChecked == true ? Layers | layer : Layers & ~layer);
        };
    }

    private void StopAnimation()
    {
        _animation.Stop();
        _elapsed.Reset();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == SceneProperty)
        {
            var hasFrame = Surface.Scene != null;
            Surface.Scene = Scene;
            // Moving objects publish new frames without resetting toolbar and animation state.
            if (hasFrame != (Scene != null)) UpdateLayers();
        }
        else if (change.Property == LayersProperty || change.Property == PredictionProperty ||
                 change.Property == AnimatePredictionProperty)
            UpdateLayers();
    }

    private void UpdateLayers()
    {
        _syncing = true;
        MarkersToggle.IsChecked = Layers.HasFlag(SceneLayers.Markers);
        NetworkToggle.IsChecked = Layers.HasFlag(SceneLayers.Network);
        RouteToggle.IsChecked = Layers.HasFlag(SceneLayers.Route);
        PredictionToggle.IsChecked = Layers.HasFlag(SceneLayers.Prediction);
        PredictionToggle.IsVisible = Prediction != null;
        _syncing = false;
        Surface.SetLayers(Layers);
        var prediction = PredictionToggle.IsChecked == true && Scene != null ? Prediction : null;
        Estimate.IsVisible = prediction != null;
        if (prediction != null)
        {
            Duration.Text = $"当前 {prediction.CurrentDuration.TotalSeconds:0.#} 秒 → 预计 {prediction.EstimatedDuration.TotalSeconds:0.#} 秒";
            var delta = prediction.DurationDelta.TotalSeconds;
            Difference.Text = delta == 0 ? "耗时相同" : $"{delta:+0.#;−0.#;0} 秒";
        }
        if (prediction != null && AnimatePrediction && this.IsAttachedToVisualTree())
        {
            _elapsed.Start();
            _animation.Start();
        }
        else StopAnimation();
        Surface.ShowPrediction(prediction, Phase);
        UpdateOverlay();
    }

    private void UpdateOverlay()
    {
        var size = Surface.Bounds.Size;
        var compact = size.Width < (Prediction is null ? 348 : 410);
        Gizmo.Margin = new Thickness(12, compact ? 60 : 12, 12, 12);
        AxisX.Kind = Surface.IsSideView ? ButtonKind.Primary : ButtonKind.Default;
        AxisY.Kind = Surface.IsFrontView ? ButtonKind.Primary : ButtonKind.Default;
        AxisZ.Kind = Surface.IsTopView ? ButtonKind.Primary : ButtonKind.Default;
        UpdateAnchor();
    }

    private void UpdateAnchor()
    {
        var size = Surface.Bounds.Size;
        if (!ReferenceEquals(_inspectedFrame, Surface.VisibleFrame) || Inspector.Anchor?.Target != Surface.SelectedTarget)
        {
            _inspectedFrame = Surface.VisibleFrame;
            Inspector.Anchor = Surface.SelectedTarget is { } target ? _inspectedFrame?.Resolve(target) : null;
        }
        var anchor = Inspector.Anchor;
        if (anchor is null || Surface.Project(anchor.Attachment) is not { } p ||
            !new Rect(size).Contains(p) || size.Width < 228 || size.Height < 238)
        {
            AnchorCanvas.IsVisible = false;
            return;
        }
        AnchorCanvas.IsVisible = true;
        const double inset = 12;
        const double height = 112;
        var width = Inspector.Width;
        var left = p.X + 48 + width + inset <= size.Width ? p.X + 48 : p.X - width - 48;
        left = Math.Clamp(left, inset, size.Width - width - inset);
        // Use the gap between the two toolbars rather than covering the route underneath.
        var toolbarEnd = Prediction == null ? 225 : 278;
        var minY = left + width > size.Width - 108 ? Gizmo.Margin.Top + 88 : left < toolbarEnd ? 60 : inset;
        var maxY = size.Height - height - (Estimate.IsVisible && left < 264 ? 58 : inset);
        var top = Math.Clamp(p.Y - 153, Math.Min(minY, maxY), maxY);
        if (p.X >= left && p.X <= left + width && p.Y >= top && p.Y <= top + height)
            top = p.Y + 20 <= maxY ? p.Y + 20 : Math.Max(inset, p.Y - height - 20);
        Canvas.SetLeft(Inspector, left);
        Canvas.SetTop(Inspector, top);
        Canvas.SetLeft(Pin, p.X - 4);
        Canvas.SetTop(Pin, p.Y - 4);
        Leader.StartPoint = p;
        Leader.EndPoint = new Point(left + width / 2, top + height / 2);
    }

    private void ClearSelection()
    {
        Surface.SetCurrentValue(SceneViewport.SelectedTargetProperty, null);
        Surface.Focus();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (e.Key == Key.Escape && !e.Handled)
        {
            ClearSelection();
            e.Handled = true;
        }
    }
}
