using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Interactivity;
using AxisKit.Core;

namespace AxisKit.Avalonia.Feedback;

public sealed class Alert : TemplatedControl
{
    public static readonly StyledProperty<string> TitleProperty =
        AvaloniaProperty.Register<Alert, string>(nameof(Title), "");
    public static readonly StyledProperty<string> DescriptionProperty =
        AvaloniaProperty.Register<Alert, string>(nameof(Description), "");
    public static readonly StyledProperty<Tone> ToneProperty =
        AvaloniaProperty.Register<Alert, Tone>(nameof(Tone), Tone.Info);
    public static readonly StyledProperty<bool> IsClosableProperty =
        AvaloniaProperty.Register<Alert, bool>(nameof(IsClosable));
    public static readonly StyledProperty<string> CloseLabelProperty =
        AvaloniaProperty.Register<Alert, string>(nameof(CloseLabel), "关闭");

    public string Title { get => GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string Description { get => GetValue(DescriptionProperty); set => SetValue(DescriptionProperty, value); }
    public Tone Tone { get => GetValue(ToneProperty); set => SetValue(ToneProperty, value); }
    public bool IsClosable { get => GetValue(IsClosableProperty); set => SetValue(IsClosableProperty, value); }
    public string CloseLabel { get => GetValue(CloseLabelProperty); set => SetValue(CloseLabelProperty, value); }

    public event EventHandler? Closed;

    private Button? _close;

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        if (_close != null) _close.Click -= OnClose;
        base.OnApplyTemplate(e);
        _close = e.NameScope.Find<Button>("PART_Close");
        if (_close != null) _close.Click += OnClose;
    }

    private void OnClose(object? sender, RoutedEventArgs args)
    {
        if (!IsClosable || !IsVisible) return;
        SetCurrentValue(IsVisibleProperty, false);
        Closed?.Invoke(this, EventArgs.Empty);
    }
}
