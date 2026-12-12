using System.Diagnostics;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AxisKit.Avalonia.Controls;
using AxisKit.Avalonia.Scene;
using AxisKit.Core.Agents.Spatial;
using static AxisKit.Avalonia.Agents.AgentLayout;

namespace AxisKit.Avalonia.Agents;

/// <summary>Two synchronized views, sharing camera orientation, zoom and absolute playback time.</summary>
public sealed class ScenarioCompare : UserControl
{
    public static readonly StyledProperty<ScenarioComparison?> ModelProperty =
        AvaloniaProperty.Register<ScenarioCompare, ScenarioComparison?>(nameof(Model));
    public ScenarioComparison? Model { get => GetValue(ModelProperty); set => SetValue(ModelProperty, value); }

    public SceneViewport BaselineView { get; } = new() { MinHeight = 220 };
    public SceneViewport CandidateView { get; } = new() { MinHeight = 220 };

    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(40) };
    private readonly Stopwatch _clock = new();
    private readonly ActionButton _play = Action("播放", ButtonKind.Primary, Glyph.Play);
    private readonly ActionButton _speed = Action("1×", ButtonKind.Subtle);
    private readonly TextBlock _left = Label("", strong: true);
    private readonly TextBlock _right = Label("", strong: true);
    private readonly TextBlock _elapsed = Label("", true);
    private readonly TextBlock _delta = Label("", true);
    private readonly Slider _slider = new() { Minimum = 0, Maximum = 1, VerticalAlignment = VerticalAlignment.Center };
    private bool _refreshing;
    private bool _syncing;
    private ScenarioComparison? _active;

    public ScenarioCompare()
    {
        AutomationProperties.SetName(_slider, "双场景回放位置");
        AutomationProperties.SetName(_speed, "播放速度");
        AutomationProperties.SetName(BaselineView, "基准场景");
        AutomationProperties.SetName(CandidateView, "对照场景");
        var header = Row("*,*", _left, _right);
        var maps = Row("*,*", Map(BaselineView), Map(CandidateView));
        var reset = Action("复位", ButtonKind.Text, Glyph.Reset);
        var tools = Row("Auto,*,Auto,Auto,Auto", _play, _slider, _elapsed, _speed, reset);
        var root = new Grid { RowDefinitions = new("Auto,*,Auto,Auto"), RowSpacing = 10 };
        Grid.SetRow(maps, 1);
        Grid.SetRow(tools, 2);
        Grid.SetRow(_delta, 3);
        root.Children.AddRange([header, maps, tools, _delta]);
        Content = root;
        Link(BaselineView, CandidateView);
        Link(CandidateView, BaselineView);
        _slider.ValueChanged += (_, _) =>
        {
            if (!_refreshing && Model != null)
            {
                var ticks = _slider.Value >= 1 ? Model.Duration.Ticks : (long)(_slider.Value * Model.Duration.Ticks);
                Model.Seek(TimeSpan.FromTicks(ticks));
            }
        };
        reset.Click += (_, _) =>
        {
            Model?.Pause();
            Model?.Seek(TimeSpan.Zero);
            BaselineView.ResetView();
        };
        _play.Click += (_, _) =>
        {
            if (Model?.IsPlaying == true) Model.Pause();
            else Model?.Play();
        };
        _speed.Click += (_, _) => Model?.SetSpeed(Model.Speed switch { 1 => 2, 2 => 4, 4 => .5, _ => 1 });
        _timer.Tick += (_, _) =>
        {
            var interval = _clock.Elapsed;
            _clock.Restart();
            if (IsEffectivelyVisible) _active?.Advance(interval);
        };
        AttachedToVisualTree += (_, _) => Observe(Model);
        DetachedFromVisualTree += (_, _) => Observe(null);
        Refresh();
    }

    private static Border Map(SceneViewport viewport) =>
        new() { CornerRadius = new CornerRadius(9), ClipToBounds = true, Child = viewport };

    private void Link(SceneViewport source, SceneViewport destination)
    {
        source.ViewChanged += (_, _) =>
        {
            if (_syncing || _refreshing) return;
            _syncing = true;
            try { destination.MatchCamera(source); }
            finally { _syncing = false; }
        };
        source.TargetPicked += (_, args) =>
        {
            destination.SelectedTarget = args.Target is { } target && destination.Scene?.Resolve(target) != null ? target : null;
        };
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != ModelProperty) return;
        if (this.IsAttachedToVisualTree()) Observe(Model);
        else Refresh();
    }

    private void Observe(ScenarioComparison? model)
    {
        _timer.Stop();
        _clock.Reset();
        if (_active != null) _active.Changed -= OnChanged;
        _active = model;
        if (_active != null) _active.Changed += OnChanged;
        Refresh();
    }

    private void OnChanged(object? sender, EventArgs args) => Refresh();

    private void Refresh()
    {
        var model = Model;
        _refreshing = true;
        try
        {
            _play.IsEnabled = _slider.IsEnabled = _speed.IsEnabled = model != null;
            BaselineView.Scene = model?.Left;
            CandidateView.Scene = model?.Right;
            _slider.Value = model == null ? 0 : (double)model.Position.Ticks / model.Duration.Ticks;
            var playing = model?.IsPlaying == true;
            _play.Content = playing ? "暂停" : model != null && model.Position == model.Duration ? "重播" : "播放";
            _play.Icon = playing ? Glyph.Stop : Glyph.Play;
            _left.Text = model == null ? "基准场景" : $"A    {model.Baseline.Name}    ·    {model.Baseline.Duration.TotalSeconds:0.#} 秒";
            _right.Text = model == null ? "对照场景" : $"B    {model.Candidate.Name}    ·    {model.Candidate.Duration.TotalSeconds:0.#} 秒";
            _elapsed.Text = model == null ? "" : $"{model.Position.TotalSeconds:0.0} / {model.Duration.TotalSeconds:0.#} s";
            _speed.Content = $"{model?.Speed ?? 1:0.#}×";
            _delta.Text = model == null ? "选择两个场景开始对比" :
                $"耗时差 B − A    {model.Difference.TotalSeconds:+0.##;−0.##;0} 秒     ·     拖动任一视口同步旋转，滚轮缩放";
            if (playing && _active != null)
            {
                if (!_timer.IsEnabled) { _clock.Restart(); _timer.Start(); }
            }
            else { _timer.Stop(); _clock.Reset(); }
        }
        finally { _refreshing = false; }
    }
}
