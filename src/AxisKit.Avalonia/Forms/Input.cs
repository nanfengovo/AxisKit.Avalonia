using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using AxisKit.Avalonia.Controls;

namespace AxisKit.Avalonia.Forms;

/// <summary>Native text editing with optional prefix, suffix, clear and password controls.</summary>
public sealed class Input : TextBox
{
    public static readonly StyledProperty<object?> PrefixProperty =
        AvaloniaProperty.Register<Input, object?>(nameof(Prefix));
    public static readonly StyledProperty<object?> SuffixProperty =
        AvaloniaProperty.Register<Input, object?>(nameof(Suffix));
    public static readonly StyledProperty<string?> PlaceholderProperty =
        AvaloniaProperty.Register<Input, string?>(nameof(Placeholder));
    public static readonly StyledProperty<bool> AllowClearProperty =
        AvaloniaProperty.Register<Input, bool>(nameof(AllowClear), true);
    public static readonly StyledProperty<bool> IsPasswordProperty =
        AvaloniaProperty.Register<Input, bool>(nameof(IsPassword));
    public static readonly StyledProperty<bool> AllowRevealProperty =
        AvaloniaProperty.Register<Input, bool>(nameof(AllowReveal));

    public object? Prefix { get => GetValue(PrefixProperty); set => SetValue(PrefixProperty, value); }
    public object? Suffix { get => GetValue(SuffixProperty); set => SetValue(SuffixProperty, value); }
    public string? Placeholder { get => GetValue(PlaceholderProperty); set => SetValue(PlaceholderProperty, value); }
    public bool AllowClear { get => GetValue(AllowClearProperty); set => SetValue(AllowClearProperty, value); }
    public bool IsPassword { get => GetValue(IsPasswordProperty); set => SetValue(IsPasswordProperty, value); }
    public bool AllowReveal { get => GetValue(AllowRevealProperty); set => SetValue(AllowRevealProperty, value); }
    public event EventHandler? Cleared;

    protected override Type StyleKeyOverride => typeof(TextBox);
    private readonly ContentControl _prefix = Adornment(true);
    private readonly ContentControl _suffix = Adornment(false);
    private static readonly Geometry Eye = StreamGeometry.Parse(
        "M2 12C5 7 8 5 12 5C16 5 19 7 22 12C19 17 16 19 12 19C8 19 5 17 2 12ZM15 12A3 3 0 1 1 9 12A3 3 0 1 1 15 12");
    private static readonly Geometry EyeOff = StreamGeometry.Parse(
        "M3 3L21 21M9 5.5Q16 3 22 12Q21 14 19 15.5M5 8Q3 10 2 12Q8 22 16 18M9 10A3 3 0 0 0 14 15");
    private readonly Button _clear = IconButton(new LineIcon { NameKey = Glyph.Close, Width = 15, Height = 15 });
    private readonly Button _reveal = IconButton(new LineIcon { Width = 18, Height = 18 });

    public Input()
    {
        Classes.Add("axis-input");
        InnerLeftContent = _prefix;
        InnerRightContent = new StackPanel
        {
            Orientation = Orientation.Horizontal,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { _clear, _reveal, _suffix }
        };
        SetLabel(_clear, "清空");
        _clear.Click += (_, _) =>
        {
            if (IsReadOnly || !AllowClear)
                return;
            SetCurrentValue(TextProperty, string.Empty);
            Focus();
            Cleared?.Invoke(this, EventArgs.Empty);
        };
        _reveal.Click += (_, _) =>
        {
            if (IsPassword && AllowReveal)
                SetCurrentValue(RevealPasswordProperty, !RevealPassword);
        };
        Refresh();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        var property = change.Property;
        if (property == PlaceholderProperty)
            SetCurrentValue(WatermarkProperty, Placeholder);
        if (property == IsPasswordProperty)
            SetCurrentValue(PasswordCharProperty, IsPassword ? '●' : '\0');
        if (property == PrefixProperty || property == SuffixProperty || property == AllowClearProperty ||
            property == AllowRevealProperty || property == IsPasswordProperty || property == RevealPasswordProperty ||
            property == IsEffectivelyEnabledProperty || property == TextProperty || property == IsReadOnlyProperty || property == IsKeyboardFocusWithinProperty)
            Refresh();
    }

    private void Refresh()
    {
        _prefix.IsVisible = (_prefix.Content = Prefix) != null;
        _suffix.IsVisible = (_suffix.Content = Suffix) != null;
        var hasText = !string.IsNullOrEmpty(Text);
        _clear.IsVisible = AllowClear && !IsReadOnly && IsEffectivelyEnabled && hasText;
        _reveal.IsVisible = IsPassword && AllowReveal;
        _reveal.IsEnabled = hasText;
        if (RevealPassword && (!hasText || !_reveal.IsVisible || !IsKeyboardFocusWithin))
            SetCurrentValue(RevealPasswordProperty, false);
        _reveal.Classes.Set("revealed", RevealPassword);
        ((LineIcon)_reveal.Content!).Data = RevealPassword ? EyeOff : Eye;
        SetLabel(_reveal, RevealPassword ? "隐藏密码" : "显示密码");
    }

    private static ContentControl Adornment(bool left) => new()
    {
        Classes = { "axis-adornment" },
        VerticalAlignment = VerticalAlignment.Center,
        VerticalContentAlignment = VerticalAlignment.Center,
        Margin = left ? new Thickness(10, 0, 0, 0) : new Thickness(0, 0, 10, 0)
    };

    private static Button IconButton(LineIcon icon)
    {
        var button = new Button { Classes = { "axis-input-action" }, Content = icon };
        icon.Bind(LineIcon.ForegroundProperty, button.GetObservable(ForegroundProperty));
        return button;
    }

    private static void SetLabel(Button button, string label)
    {
        AutomationProperties.SetName(button, label);
        ToolTip.SetTip(button, label);
    }
}
