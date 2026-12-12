using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.Styling;
using AxisKit.Avalonia.Controls;
using AxisKit.Avalonia.Scene;
using AxisKit.Core.Scene;

namespace AxisKit.Tests.Scene;

public sealed class RenderingTests
{
    private static DrawingGroup Draw(Control control, double width, double height)
    {
        var size = new Size(width, height);
        control.Measure(size);
        control.Arrange(new Rect(size));
        var group = new DrawingGroup();
        using (var context = group.Open())
            control.Render(context);
        return group;
    }

    [AvaloniaFact]
    public void WorkshopRendersInOrbitAndPlanViews()
    {
        var viewport = new SceneViewport { Scene = SceneSamples.Workshop() };
        Assert.True(viewport.Focusable);
        Assert.True(Draw(viewport, 620, 360).Children.Count > 20);
        viewport.TopView();
        viewport.ZoomBy(1.2);
        Assert.True(Draw(viewport, 320, 160).Children.Count > 20);
        viewport.ResetView();
        Assert.Throws<ArgumentOutOfRangeException>(() => viewport.ZoomBy(double.NaN));
    }

    [AvaloniaFact]
    public void TrendHandlesMissingAndExtremeValues()
    {
        var trend = new TrendPlot { Unit = "ms" };
        var window = new Window { Content = trend, RequestedThemeVariant = ThemeVariant.Dark };
        window.Show();
        try
        {
            Assert.NotEmpty(Draw(trend, 320, 120).Children);
            trend.Values = [double.NaN, double.PositiveInfinity];
            Assert.NotEmpty(Draw(trend, 320, 120).Children);
            trend.Values = [0];
            Assert.NotEmpty(Draw(trend, 70, 24).Children);
            trend.Values = [0, 0, 0];
            Assert.NotEmpty(Draw(trend, 320, 120).Children);
            trend.Values = [-double.MaxValue, 0, double.NaN, 2, double.MaxValue];
            Assert.NotEmpty(Draw(trend, 400, 120).Children);
        }
        finally
        {
            window.Close();
        }
    }
}
