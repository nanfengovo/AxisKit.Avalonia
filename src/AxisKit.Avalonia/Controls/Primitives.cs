using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Interactivity;

namespace AxisKit.Avalonia.Controls;

public enum ButtonKind { Default, Primary, Subtle, Text, Danger }
public enum ControlSize { Small, Medium, Large }

/// <summary>A native command button with optional lead glyph and busy state.</summary>
public sealed class ActionButton : Button
{
    public static readonly StyledProperty<ButtonKind> KindProperty =
        AvaloniaProperty.Register<ActionButton, ButtonKind>(nameof(Kind));
    public static readonly StyledProperty<ControlSize> SizeProperty =
        AvaloniaProperty.Register<ActionButton, ControlSize>(nameof(Size), ControlSize.Medium);
    public static readonly StyledProperty<Glyph> IconProperty =
        AvaloniaProperty.Register<ActionButton, Glyph>(nameof(Icon));
    public static readonly StyledProperty<bool> IsBusyProperty =
        AvaloniaProperty.Register<ActionButton, bool>(nameof(IsBusy));

    public ButtonKind Kind { get => GetValue(KindProperty); set => SetValue(KindProperty, value); }
    public ControlSize Size { get => GetValue(SizeProperty); set => SetValue(SizeProperty, value); }
    public Glyph Icon { get => GetValue(IconProperty); set => SetValue(IconProperty, value); }
    public bool IsBusy { get => GetValue(IsBusyProperty); set => SetValue(IsBusyProperty, value); }

    protected override bool IsEnabledCore => base.IsEnabledCore && !IsBusy;
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == IsBusyProperty) UpdateIsEffectivelyEnabled();
        if (change.Property == IconProperty || change.Property == IsBusyProperty)
            PseudoClasses.Set(":glyph", Icon != Glyph.None && !IsBusy);
    }
}

public sealed class SurfaceCard : ContentControl
{
    public static readonly StyledProperty<string?> TitleProperty =
        AvaloniaProperty.Register<SurfaceCard, string?>(nameof(Title));
    public static readonly StyledProperty<object?> ExtraProperty =
        AvaloniaProperty.Register<SurfaceCard, object?>(nameof(Extra));
    public string? Title { get => GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public object? Extra { get => GetValue(ExtraProperty); set => SetValue(ExtraProperty, value); }
}

public sealed class Avatar : ContentControl
{
    public static readonly StyledProperty<double> DiameterProperty =
        AvaloniaProperty.Register<Avatar, double>(nameof(Diameter), 36, validate: d => double.IsFinite(d) && d > 0);
    public double Diameter { get => GetValue(DiameterProperty); set => SetValue(DiameterProperty, value); }
}

public sealed class Breadcrumb : ItemsControl
{
    public static readonly StyledProperty<System.Windows.Input.ICommand?> NavigateProperty =
        AvaloniaProperty.Register<Breadcrumb, System.Windows.Input.ICommand?>(nameof(Navigate));

    public System.Windows.Input.ICommand? Navigate { get => GetValue(NavigateProperty); set => SetValue(NavigateProperty, value); }
    public event EventHandler<string>? Invoked;

    public Breadcrumb()
    {
        ContainerPrepared += (_, e) => e.Container.Classes.Set("axis-first", e.Index == 0);
        ContainerIndexChanged += (_, e) => e.Container.Classes.Set("axis-first", e.NewIndex == 0);
        AddHandler(Button.ClickEvent, (_, e) =>
        {
            if (e.Source is not Button { Content: string segment }) return;
            if (Navigate?.CanExecute(segment) == false) return;
            Navigate?.Execute(segment);
            Invoked?.Invoke(this, segment);
        });
    }
}
