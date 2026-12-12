using Avalonia;
using Avalonia.Controls.Primitives;
using AxisKit.Core;

namespace AxisKit.Avalonia.Data;

/// <summary>Values are formatted by the host, so rounding, units and localization remain explicit.</summary>
public sealed class Statistic : TemplatedControl
{
    public static readonly StyledProperty<string> TitleProperty =
        AvaloniaProperty.Register<Statistic, string>(nameof(Title), "");
    public static readonly StyledProperty<string> ValueProperty =
        AvaloniaProperty.Register<Statistic, string>(nameof(Value), "—");
    public static readonly StyledProperty<string> SuffixProperty =
        AvaloniaProperty.Register<Statistic, string>(nameof(Suffix), "");
    public static readonly StyledProperty<string> DescriptionProperty =
        AvaloniaProperty.Register<Statistic, string>(nameof(Description), "");
    public static readonly StyledProperty<Tone> ToneProperty =
        AvaloniaProperty.Register<Statistic, Tone>(nameof(Tone));

    public string Title { get => GetValue(TitleProperty); set => SetValue(TitleProperty, value); }
    public string Value { get => GetValue(ValueProperty); set => SetValue(ValueProperty, value); }
    public string Suffix { get => GetValue(SuffixProperty); set => SetValue(SuffixProperty, value); }
    public string Description { get => GetValue(DescriptionProperty); set => SetValue(DescriptionProperty, value); }
    public Tone Tone { get => GetValue(ToneProperty); set => SetValue(ToneProperty, value); }
}
