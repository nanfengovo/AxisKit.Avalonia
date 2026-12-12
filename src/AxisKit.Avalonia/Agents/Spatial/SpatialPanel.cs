using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using AxisKit.Core.Agents;
using AxisKit.Core.Agents.Spatial;

namespace AxisKit.Avalonia.Agents;

/// <summary>Subscribes only while attached. Hosts provide a separate context per scene domain.</summary>
public abstract class SpatialPanel : UserControl
{
    public static readonly StyledProperty<SpatialContext?> ContextProperty =
        AvaloniaProperty.Register<SpatialPanel, SpatialContext?>(nameof(Context));
    public SpatialContext? Context { get => GetValue(ContextProperty); set => SetValue(ContextProperty, value); }
    private SpatialContext? _active;

    protected SpatialPanel()
    {
        AttachedToVisualTree += (_, _) => Listen(Context);
        DetachedFromVisualTree += (_, _) => Listen(null);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != ContextProperty) return;
        ResetContext();
        if (this.IsAttachedToVisualTree()) Listen(Context);
        if (_active == null) Refresh();
    }

    protected virtual void ResetContext() { }
    protected abstract void Refresh();
    protected virtual void Mention(AgentEntity entity) { }

    private void Listen(SpatialContext? context)
    {
        if (_active != null)
        {
            _active.Changed -= OnChanged;
            _active.ReferenceRequested -= OnMention;
        }
        _active = context;
        if (_active == null) return;
        _active.Changed += OnChanged;
        _active.ReferenceRequested += OnMention;
        Refresh();
    }

    private void OnChanged(object? sender, EventArgs args) => Refresh();
    private void OnMention(object? sender, AgentEntity entity) => Mention(entity);
}
