using System.Diagnostics;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AxisKit.Avalonia.Controls;
using AxisKit.Core.Agents.Diagnostics;
using static AxisKit.Avalonia.Agents.AgentLayout;

namespace AxisKit.Avalonia.Agents;

/// <summary>Display-only replay clock. Share Recording with a RunInspector or a scene.</summary>
public sealed class EventReplay : UserControl
{
    public static readonly StyledProperty<RunRecording?> RecordingProperty =
        AvaloniaProperty.Register<EventReplay, RunRecording?>(nameof(Recording));
    public RunRecording? Recording { get => GetValue(RecordingProperty); set => SetValue(RecordingProperty, value); }
    private readonly DispatcherTimer _timer = new() { Interval = TimeSpan.FromMilliseconds(35) };
    private readonly Stopwatch _clock = new();
    private readonly ActionButton _play = Action("播放", ButtonKind.Primary, Glyph.Play);
    private readonly ActionButton _prev = Action("上帧");
    private readonly ActionButton _next = Action("下帧");
    private readonly ActionButton _live = Action("实时", ButtonKind.Text, Glyph.Pulse);
    private readonly TextBlock _clockLabel = Label("", true);
    private readonly Slider _slider = new() { Minimum = 0, TickFrequency = 1, IsSnapToTickEnabled = true };
    private readonly ComboBox _rate = new() { ItemsSource = new[] { "0.5×", "1×", "2×", "4×" }, SelectedIndex = 1, MinWidth = 82 };
    private bool _updating;
    public double Speed => _rate.SelectedIndex switch { 0 => 0.5, 2 => 2, 3 => 4, _ => 1 };

    public EventReplay()
    {
        AutomationProperties.SetName(_slider, "事件帧");
        AutomationProperties.SetName(_rate, "播放速度");
        Content = new StackPanel { Spacing = 6, Children = {
            Row("Auto,Auto,Auto,*,Auto,Auto", _play, _prev, _next, _clockLabel, _rate, _live), _slider } };
        _play.Click += (_, _) =>
        {
            if (Recording?.Mode == PlaybackMode.Playing) Recording.Pause();
            else Recording?.Play();
        };
        _prev.Click += (_, _) => { if (Recording is { Index: > 0 } r) r.Seek(r.Index - 1); };
        _next.Click += (_, _) => { if (Recording is { } r && r.Index + 1 < r.Frames.Count) r.Seek(r.Index + 1); };
        _live.Click += (_, _) => Recording?.Follow();
        _slider.ValueChanged += (_, _) =>
        {
            if (!_updating && Recording is { } r && r.Frames.Count > 0) r.Seek((int)Math.Round(_slider.Value));
        };
        _timer.Tick += (_, _) =>
        {
            var elapsed = _clock.Elapsed;
            _clock.Restart();
            Recording?.Advance(elapsed, Speed);
        };
        AttachedToVisualTree += (_, _) => { if (Recording != null) Recording.Changed += Changed; RenderState(); };
        DetachedFromVisualTree += (_, _) =>
        {
            _timer.Stop();
            _clock.Reset();
            if (Recording is not { } r) return;
            r.Changed -= Changed;
            if (r.Mode == PlaybackMode.Playing) r.Pause();
        };
        RenderState();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != RecordingProperty) return;
        _timer.Stop();
        if (change.OldValue is RunRecording old) old.Changed -= Changed;
        if (this.IsAttachedToVisualTree() && Recording != null) Recording.Changed += Changed;
        RenderState();
    }

    private void Changed(object? sender, EventArgs e) => RenderState();
    private void RenderState()
    {
        var count = Recording?.Frames.Count ?? 0;
        var index = Recording?.Index ?? -1;
        var playing = Recording?.Mode == PlaybackMode.Playing;
        _play.Content = playing ? "暂停" : "播放";
        _play.Icon = playing ? Glyph.Stop : Glyph.Play;
        _play.IsEnabled = _slider.IsEnabled = count > 1;
        _prev.IsEnabled = index > 0;
        _next.IsEnabled = index + 1 < count;
        _live.IsEnabled = Recording?.Mode == PlaybackMode.Paused || playing;
        _clockLabel.Text = $"{index + 1} / {count}     +{Recording?.Current?.Offset.TotalSeconds ?? 0:0.00} s";
        _updating = true;
        _slider.Maximum = Math.Max(1, count - 1);
        _slider.Value = Math.Max(0, index);
        _updating = false;
        if (playing && !_timer.IsEnabled && this.IsAttachedToVisualTree()) { _clock.Restart(); _timer.Start(); }
        if (!playing) _timer.Stop();
    }
}
