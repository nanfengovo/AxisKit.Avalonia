using Avalonia;
using Avalonia.Animation;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Headless.XUnit;
using Avalonia.Media;
using Avalonia.VisualTree;
using AxisKit.Avalonia.Forms;

namespace AxisKit.Tests.Forms;

public sealed class EnterpriseFormTests
{
    [AvaloniaFact]
    public void LeftCaptionAndFeedbackFollowTheEditorWithoutReplacingIt()
    {
        var input = new Input { Text = "draft" };
        var field = new FormField { Label = "项目", Content = input, Error = "请输入其他名称", IsRequired = true };
        var window = new Window { Content = field, Width = 400, Height = 160, Classes = { "axis" } };
        window.Show();
        try
        {
            var feedback = field.GetVisualDescendants().OfType<TextBlock>().Single(b => b.Name == "PART_Feedback");
            Point Offset(Control control) => control.TranslatePoint(default, field)!.Value;
            Assert.True(Offset(input).Y > 0);
            field.LabelPlacement = FormLabelPlacement.Left;
            window.UpdateLayout();
            Assert.Equal(84, Offset(input).X);
            var caption = field.GetVisualDescendants().OfType<Grid>().Single(b => b.Name == "PART_Caption");
            var center = Offset(caption).Y + caption.Bounds.Height / 2;
            Assert.InRange(Offset(input).Y + input.Bounds.Height / 2, center - 2, center + 2);
            Assert.Equal(Offset(input).X, Offset(feedback).X);
            field.LabelWidth = 104;
            window.UpdateLayout();
            Assert.Equal(104, Offset(input).X);
            Assert.Equal(104, Offset(feedback).X);
            field.Label = null;
            window.UpdateLayout();
            Assert.Equal(0, Offset(input).X);
            Assert.Equal("draft", input.Text);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task EditsResetAndNewValidationInvalidatePendingResponses()
    {
        var input = new Input { Text = "first" };
        var field = new FormField { Content = input, Help = "hint", IsRequired = true };
        var window = new Window { Content = field };
        window.Show();
        try
        {
            var old = new TaskCompletionSource<string?>();
            field.AsyncValidator = (_, _) => old.Task;
            var first = field.ValidateAsync();
            Assert.True(field.IsValidating);
            input.Text = "second";
            Assert.False(field.IsValidating);
            field.AsyncValidator = (_, _) => Task.FromResult<string?>("already exists");
            Assert.False(await field.ValidateAsync());
            old.SetResult("stale");
            Assert.False(await first);
            Assert.Equal("already exists", field.Feedback);
            var pending = new TaskCompletionSource<string?>();
            field.AsyncValidator = (_, ct) =>
            {
                ct.Register(() => pending.TrySetCanceled(ct));
                return pending.Task;
            };
            var second = field.ValidateAsync();
            field.ResetValidation();
            Assert.False(await second);
            Assert.Equal("hint", field.Feedback);
            input.Text = "";
            Assert.False(await field.ValidateAsync());
            Assert.Equal(field.RequiredMessage, field.Feedback);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void TextAdornmentAndSlidingIndicatorUseActualLayoutBounds()
    {
        var input = new Input { Text = "Axis", Prefix = "@", IsPassword = true, AllowReveal = true };
        var segments = new Segmented { Width = 314, ItemsSource = new[] { "A", "B", "C" }, SelectedIndex = 1 };
        var window = new Window { Content = new StackPanel { Children = { input, segments } }, Width = 400, Height = 160 };
        window.Show();
        try
        {
            var eye = input.GetVisualDescendants().OfType<Button>().Single(b => AutomationProperties.GetName(b) == "显示密码");
            var presenter = input.GetVisualDescendants().OfType<TextPresenter>().Single();
            double Center(Control control) => control.TranslatePoint(new Point(0, control.Bounds.Height / 2), input)!.Value.Y;
            Assert.InRange(Math.Abs(Center(eye) - Center(presenter)), 0, 2);
            var indicator = segments.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "PART_Indicator");
            Assert.Equal(segments.ContainerFromIndex(1)!.Bounds.Width, indicator.Bounds.Width);
            var transform = Assert.IsType<TranslateTransform>(indicator.RenderTransform);
            Assert.Equal(segments.ContainerFromIndex(1)!.Bounds.X, transform.X);
            Assert.Equal(TimeSpan.FromMilliseconds(160), Assert.IsType<DoubleTransition>(Assert.Single(transform.Transitions!)).Duration);
        }
        finally { window.Close(); }
    }
}
