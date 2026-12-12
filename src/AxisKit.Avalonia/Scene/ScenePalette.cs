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

    public IBrush Canvas { get; } = Material.Brush(dark ? "#171717" : "#F4F4F3");
    public Material Slab { get; } = dark
        ? Material.From("#262626", "#111111", "#3A3A39")
        : Material.From("#FEFEFD", "#BEBEBB", "#D7D7D4");
    public Material Frame { get; } = dark
        ? Material.From("#A5A5A3", "#555554", "#777775")
        : Material.From("#DBDBD8", "#8F8F8C", "#B0B0AD");
    public Material Alloy { get; } = dark
        ? Material.From("#DDDDDA", "#8B8B88", "#AEAEAA")
        : Material.From("#FAFAF9", "#BABAB6", "#E0E0DD");
    public Material Accent { get; } = Material.From("#E8BD80", "#A76026", "#CC8B4D");
    public Material Chassis { get; } = Material.From("#484846", "#151514", "#292928");
    public Material Freight { get; } = Material.From("#E5D1B3", "#AD865B", "#C8A576");
    public IBrush Path { get; } = Material.Brush(dark ? "#383837" : "#E7E7E4");
    public IBrush Track { get; } = Material.Brush(dark ? "#828280" : "#A6A6A2");
    public IBrush Highlight { get; } = Material.Brush(dark ? "#E8E8E6" : "#353534");
    public IBrush Shadow { get; } = Material.Brush(dark ? "#60000000" : "#22000000");
    public IBrush Grid { get; } = Material.Brush(dark ? "#333332" : "#EFEFED");
    public IBrush Text { get; } = Material.Brush(dark ? "#F5F5F4" : "#313130");
    public IBrush Badge { get; } = Material.Brush(dark ? "#30302F" : "#282827");
    public IBrush BadgeEdge { get; } = Material.Brush(dark ? "#8A8A87" : "#282827");
    public IBrush Lead { get; } = Material.Brush(dark ? "#D5D5D3" : "#4A4A48");
    public IBrush Loaded { get; } = Material.Brush("#FFBD54");
    public IBrush MarkerText { get; } = Material.Brush(dark ? "#CDCDCA" : "#51514F");
    public IBrush TextOutline { get; } = Material.Brush(dark ? "#20201F" : "#FEFEFD");
    public IBrush Suggested { get; } = Material.Brush(dark ? "#F6B967" : "#A44F0B");
    public IBrush Selection { get; } = Material.Brush(dark ? "#FAFAF9" : "#111110");
}
