using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;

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
    private readonly Button _clear = IconButton("M 1,0 L 6,5 L 11,0 L 12,1 L 7,6 L 12,11 L 11,12 L 6,7 L 1,12 L 0,11 L 5,6 L 0,1 Z");
    private readonly Button _reveal = IconButton(
        "M 0,6 Q 9,-6 18,6 Q 9,18 0,6 Z M 2,6 Q 9,15 16,6 Q 9,-3 2,6 Z M 6,6 A 3,3 0 1 0 12,6 A 3,3 0 1 0 6,6 Z", 16);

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
            property == TextProperty || property == IsReadOnlyProperty || property == IsKeyboardFocusWithinProperty)
            Refresh();
    }

    private void Refresh()
    {
        _prefix.IsVisible = (_prefix.Content = Prefix) != null;
        _suffix.IsVisible = (_suffix.Content = Suffix) != null;
        var hasText = !string.IsNullOrEmpty(Text);
        _clear.IsVisible = AllowClear && !IsReadOnly && hasText;
        _reveal.IsVisible = IsPassword && AllowReveal && hasText;
        if (RevealPassword && (!_reveal.IsVisible || !IsKeyboardFocusWithin))
            SetCurrentValue(RevealPasswordProperty, false);
        _reveal.Classes.Set("revealed", RevealPassword);
        SetLabel(_reveal, RevealPassword ? "隐藏密码" : "显示密码");
    }

    private static ContentControl Adornment(bool left) => new()
    {
        Classes = { "axis-adornment" },
        VerticalContentAlignment = VerticalAlignment.Center,
        Margin = left ? new Thickness(10, 0, 0, 0) : new Thickness(0, 0, 10, 0)
    };

    private static Button IconButton(string shape, double width = 11) => new()
    {
        Classes = { "axis-input-action" },
        Content = new PathIcon { Data = StreamGeometry.Parse(shape), Width = width, Height = 11 }
    };

    private static void SetLabel(Button button, string label)
    {
        AutomationProperties.SetName(button, label);
        ToolTip.SetTip(button, label);
    }
}
