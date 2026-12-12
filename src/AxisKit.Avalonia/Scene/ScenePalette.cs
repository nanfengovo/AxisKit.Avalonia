using Avalonia.Media;
using Avalonia.Media.Immutable;

namespace AxisKit.Avalonia.Scene;

internal sealed record Material(IBrush Top, IBrush Front, IBrush Side)
{
    public static Material From(string top, string front, string side) =>
        new(Brush(top), Brush(front), Brush(side));

    public static IBrush Brush(string hex) => new ImmutableSolidColorBrush(Color.Parse(hex));
}

internal sealed class ScenePalette(bool dark)
{
    public static ScenePalette Light { get; } = new(false);
    public static ScenePalette Dark { get; } = new(true);

    public IBrush Canvas { get; } = Material.Brush(dark ? "#0E1827" : "#EDF3F9");
    public Material Slab { get; } = dark
        ? Material.From("#18293E", "#102032", "#25394F")
        : Material.From("#FAFCFF", "#B1C5D9", "#CFDEEB");
    public Material Frame { get; } = dark
        ? Material.From("#829BB6", "#48617D", "#5A7594")
        : Material.From("#D6E2EF", "#869FBA", "#A5BED6");
    public Material Alloy { get; } = dark
        ? Material.From("#B6C9E1", "#6A83A0", "#8BA2BC")
        : Material.From("#F5FBFF", "#B4C6DB", "#D5E3F0");
    public Material Accent { get; } = Material.From("#31C4FB", "#0369B1", "#0C93D2");
    public Material Chassis { get; } = Material.From("#405670", "#122137", "#223953");
    public Material Freight { get; } = Material.From("#FFE098", "#CD8438", "#EDA954");
    public IBrush Path { get; } = Material.Brush(dark ? "#30465F" : "#D2E1EF");
    public IBrush Track { get; } = Material.Brush(dark ? "#547393" : "#9BB6CE");
    public IBrush Highlight { get; } = Material.Brush(dark ? "#35D4FF" : "#0878DA");
    public IBrush Halo { get; } = Material.Brush(dark ? "#4848CBFE" : "#4627B6FC");
    public IBrush Shadow { get; } = Material.Brush(dark ? "#58061020" : "#23718BA7");
    public IBrush Grid { get; } = Material.Brush(dark ? "#253B53" : "#E3ECF5");
    public IBrush Text { get; } = Material.Brush(dark ? "#EAF4FF" : "#294460");
    public IBrush Badge { get; } = Material.Brush(dark ? "#214667" : "#075DA6");
}
