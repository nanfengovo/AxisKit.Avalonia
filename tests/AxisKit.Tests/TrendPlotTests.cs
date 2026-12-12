using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Media;
using AxisKit.Avalonia.Controls;

namespace AxisKit.Tests;

public sealed class TrendPlotTests
{
    [AvaloniaFact]
    public void PointerAndKeyboardInspectFiniteSamplesAndReplacementClearsTheCursor()
    {
        var plot = new TrendPlot { Values = [1, double.NaN, 9, 2, 3], Unit = "ms" };
        var window = new Window { Width = 580, Height = 240, Content = plot };
        window.Show();
        try
        {
            void Render()
            {
                using var context = new DrawingGroup().Open();
                plot.Render(context);
            }
            Render();
            window.MouseMove(new Point(300, 100));
            Assert.Equal(2, plot.HoveredIndex);
            Render();
            Assert.True(plot.Focus());
            window.KeyPressQwerty(PhysicalKey.ArrowLeft, RawInputModifiers.None);
            Assert.Equal(0, plot.HoveredIndex);
            window.KeyPressQwerty(PhysicalKey.End, RawInputModifiers.None);
            Assert.Equal(4, plot.HoveredIndex);
            plot.Values = [-double.MaxValue, double.MaxValue, double.PositiveInfinity, 0];
            Assert.Equal(-1, plot.HoveredIndex);
            Render();
            plot.Smooth = false;
            Render();
            plot.Values = [double.NaN];
            Render();
        }
        finally { window.Close(); }
    }
}
