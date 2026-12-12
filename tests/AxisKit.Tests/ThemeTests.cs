using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using AxisKit.Avalonia.Controls;
using Path = Avalonia.Controls.Shapes.Path;

namespace AxisKit.Tests;

public class ThemeTests
{
    [AvaloniaFact]
    public void SwitchingThemeInPlaceKeepsControlsLegibleAndNeutral()
    {
        var action = new ActionButton { Kind = ButtonKind.Primary, Content = "OK", Icon = Glyph.Check };
        var check = new CheckBox { IsChecked = true };
        var window = new Window
        {
            Classes = { "axis" },
            Content = new StackPanel { Children = { action, check } }
        };
        window.Show();
        try
        {
            foreach (var variant in new[] { ThemeVariant.Dark, ThemeVariant.Light, ThemeVariant.Dark })
            {
                window.RequestedThemeVariant = variant;
                window.UpdateLayout();
                var canvas = Brush(window.Background);
                var primary = Brush(action.Background);
                Assert.Equal(canvas.R, canvas.B);
                Assert.Equal(canvas.G, canvas.B);
                Assert.Equal(variant == ThemeVariant.Dark, primary.R > canvas.R);
                CheckContrast(primary, Brush(action.Foreground));
                var glyph = check.GetVisualDescendants().OfType<Path>().Single(p => p.Name == "CheckGlyph");
                var rectangle = check.GetVisualDescendants().OfType<Border>().Single(p => p.Name == "NormalRectangle");
                CheckContrast(Brush(glyph.Fill), Brush(rectangle.Background));
                foreach (var role in new[] { "Success", "Warning", "Error", "Info" })
                    CheckContrast(Token(role), Token(role + "Fill"));
                CheckContrast(Token("Muted"), Token("Panel"));
                CheckContrast(Token("Muted"), Token("Canvas"));
                CheckContrast(Token("Muted"), Token("Subtle"));

                Color Token(string role)
                {
                    Assert.True(window.TryFindResource("Axis" + role, variant, out var value));
                    return Brush(value);
                }
            }
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ContextSelectionRemainsLegibleAcrossThemes()
    {
        var viewer = new AxisKit.Avalonia.Agents.ContextViewer { Root = new("Selected", "Sample") };
        var window = new Window { Classes = { "axis" }, Content = viewer, Width = 720, Height = 340 };
        window.Show();
        try
        {
            foreach (var variant in new[] { ThemeVariant.Dark, ThemeVariant.Light, ThemeVariant.Dark })
            {
                window.RequestedThemeVariant = variant;
                window.UpdateLayout();
                var item = viewer.GetVisualDescendants().OfType<TreeViewItem>().Single();
                Assert.True(item.IsSelected);
                var header = Assert.IsType<TextBlock>(item.Header);
                var background = item.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "PART_LayoutRoot");
                Assert.True(window.TryFindResource("AxisInfoFill", variant, out var fill));
                Assert.Equal(Brush(fill), Brush(background.Background));
                CheckContrast(Brush(header.Foreground), Brush(background.Background));
            }
        }
        finally { window.Close(); }
    }

    private static Color Brush(object? value) => Assert.IsAssignableFrom<ISolidColorBrush>(value).Color;

    private static void CheckContrast(Color foreground, Color background)
    {
        static double Linear(double channel) => channel <= .04045 ? channel / 12.92 : Math.Pow((channel + .055) / 1.055, 2.4);
        static double Luminance(Color color) =>
            .2126 * Linear(color.R / 255d) + .7152 * Linear(color.G / 255d) + .0722 * Linear(color.B / 255d);
        var a = Luminance(foreground);
        var b = Luminance(background);
        var ratio = (Math.Max(a, b) + .05) / (Math.Min(a, b) + .05);
        Assert.True(ratio >= 4.5, $"{foreground} / {background} contrast {ratio:F2}");
    }
}
