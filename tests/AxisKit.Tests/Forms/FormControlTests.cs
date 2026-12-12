using System.Collections.ObjectModel;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.VisualTree;
using AxisKit.Avalonia.Forms;
using Input = AxisKit.Avalonia.Forms.Input;

namespace AxisKit.Tests.Forms;

public sealed class FormControlTests
{
    private static void Show(Control editor, Action<Window> test)
    {
        var window = new Window { Classes = { "axis" }, Content = editor, Width = 420, Height = 240 };
        window.Show();
        try { test(window); }
        finally { window.Close(); }
    }

    private static void Press(Window window, PhysicalKey key)
    {
        window.KeyPressQwerty(key, RawInputModifiers.None);
        window.KeyReleaseQwerty(key, RawInputModifiers.None);
    }

    private static void Click(Control target)
    {
        var host = TopLevel.GetTopLevel(target)!;
        var point = target.TranslatePoint(new Point(target.Bounds.Width / 2, target.Bounds.Height / 2), host)!.Value;
        host.MouseMove(point);
        host.MouseDown(point, MouseButton.Left);
        host.MouseUp(point, MouseButton.Left);
    }

    [AvaloniaFact]
    public void FieldShowsHelpRequiredAndExternalErrorsWithoutOverwritingBindings()
    {
        var input = new Input { Placeholder = "name" };
        var field = new FormField { Label = "Account", Content = input, Help = "help", IsRequired = true };
        Show(field, _ =>
        {
            Assert.Equal("Account", AutomationProperties.GetName(input));
            Assert.True(AutomationProperties.GetIsRequiredForForm(input));
            Assert.Equal("help", field.Feedback);
            Assert.False(field.Validate());
            Assert.True(field.GetVisualDescendants().OfType<Border>().Single(b => b.Name == "PART_Invalid").IsVisible);
            Assert.Equal(field.RequiredMessage, AutomationProperties.GetHelpText(input));
            input.Text = "valid";
            Assert.Equal("help", field.Feedback);
            field.Error = "conflict";
            Assert.False(field.Validate());
            Assert.Equal("conflict", field.Feedback);
            field.Error = null;
            Assert.True(field.Validate());
            Assert.Equal("name", input.Watermark);
            Assert.Equal("help", field.Feedback);
        });
    }

    [AvaloniaFact]
    public void PasswordRevealIsOptInAndClearReturnsFocus()
    {
        var input = new Input { Text = "sample", Prefix = "@", Suffix = "m", IsPassword = true };
        var next = new Button { Content = "next" };
        Show(new StackPanel { Children = { input, next } }, window =>
        {
            var buttons = input.GetVisualDescendants().OfType<Button>().ToArray();
            var clear = Assert.Single(buttons, button => AutomationProperties.GetName(button) == "清空");
            var reveal = Assert.Single(buttons, button => AutomationProperties.GetName(button) == "显示密码");
            Assert.NotEqual('\0', input.PasswordChar);
            Assert.False(reveal.IsVisible);
            input.AllowReveal = true;
            Assert.True(reveal.IsVisible);
            Assert.True(reveal.Focus());
            Press(window, PhysicalKey.Space);
            Assert.True(input.RevealPassword);
            next.Focus();
            Assert.False(input.RevealPassword);
            clear.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal("", input.Text);
            Assert.True(input.IsFocused);
            Assert.False(clear.IsVisible);
            input.Text = "value";
            input.IsReadOnly = true;
            Assert.False(clear.IsVisible);
        });
    }

    [AvaloniaFact]
    public void SelectSearchCommitsOnlyExplicitOptionsAndEscRestores()
    {
        var items = new ObservableCollection<string>(["Blue", "Green", "Yellow"]);
        var select = new SearchSelect { ItemsSource = items, SelectedItem = "Blue" };
        Show(new StackPanel { Children = { select } }, window =>
        {
            var editor = select.GetVisualDescendants().OfType<Input>().Single();
            select.Open();
            Assert.True(select.IsDropDownOpen);
            Assert.True(editor.IsFocused);
            Press(window, PhysicalKey.ArrowDown);
            Press(window, PhysicalKey.Enter);
            Assert.Equal("Green", select.SelectedItem);
            Assert.False(select.IsDropDownOpen);
            select.Open();
            window.KeyTextInput("zzz");
            Press(window, PhysicalKey.Enter);
            Assert.True(select.IsDropDownOpen);
            Assert.Equal("Green", select.SelectedItem);
            Press(window, PhysicalKey.Escape);
            Assert.Equal("Green", editor.Text);
            select.Open();
            window.KeyTextInput("ell");
            Press(window, PhysicalKey.Enter);
            Assert.Equal("Yellow", select.SelectedItem);
            items.Remove("Yellow");
            Assert.Null(select.SelectedItem);
            select.SelectedItem = "Green";
            select.ClearSelection();
            Assert.Null(select.SelectedItem);
            Assert.Equal("", editor.Text);
        });
    }

    [AvaloniaFact]
    public void PointerOpensSearchPopupCommitsChoiceAndClears()
    {
        var select = new SearchSelect { ItemsSource = ["Red", "Blue"] };
        Show(new StackPanel { Children = { select } }, _ =>
        {
            var editor = select.GetVisualDescendants().OfType<Input>().Single();
            Click(editor);
            Assert.True(select.IsDropDownOpen);
            var popup = select.GetVisualDescendants().OfType<Popup>().Single();
            var list = popup.Child!.GetVisualDescendants().OfType<ListBox>().Single();
            Click(list.ContainerFromIndex(1)!);
            Assert.Equal("Blue", select.SelectedItem);
            Assert.False(select.IsDropDownOpen);
            var clear = editor.GetVisualDescendants().OfType<Button>()
                .Single(button => AutomationProperties.GetName(button) == "清空");
            Click(clear);
            Assert.Null(select.SelectedItem);
        });
    }

    [AvaloniaFact]
    public void NonClearableSelectHidesClearAndStillAllowsChangingTheChoice()
    {
        var select = new SearchSelect { ItemsSource = ["Red", "Blue"], SelectedItem = "Red", AllowClear = false };
        Show(new StackPanel { Children = { select } }, window =>
        {
            var editor = select.GetVisualDescendants().OfType<Input>().Single();
            var clear = editor.GetVisualDescendants().OfType<Button>()
                .Single(button => AutomationProperties.GetName(button) == "清空");
            Assert.False(clear.IsVisible);
            Click(editor);
            Press(window, PhysicalKey.ArrowDown);
            Press(window, PhysicalKey.Enter);
            Assert.Equal("Blue", select.SelectedItem);
            Assert.False(clear.IsVisible);
            select.AllowClear = true;
            Assert.True(clear.IsVisible);
        });
    }

    [AvaloniaFact]
    public void NumberStepperIsCompactAndKeepsNativeSpinAndLimitBehavior()
    {
        var number = new NumberInput { Minimum = 1, Maximum = 5, Increment = 2, Value = 3, Unit = "m" };
        var native = new NumericUpDown();
        Show(new StackPanel { Children = { number, native } }, window =>
        {
            var buttons = number.GetVisualDescendants().OfType<RepeatButton>().ToArray();
            var increase = buttons.Single(b => b.Name == "PART_IncreaseButton");
            var decrease = buttons.Single(b => b.Name == "PART_DecreaseButton");
            Assert.Equal(increase.Bounds.Right, decrease.Bounds.Left);
            Assert.All(buttons, button =>
            {
                Assert.Equal(26, button.Bounds.Width);
                Assert.Equal(number.Bounds.Height - 2, button.Bounds.Height);
                var icon = Assert.IsType<PathIcon>(button.Content);
                Assert.Equal(new Size(12, 6), icon.Bounds.Size);
            });
            Assert.All(native.GetVisualDescendants().OfType<RepeatButton>(), b => Assert.True(b.Bounds.Width > 26));

            Click(increase);
            Assert.Equal(5m, number.Value);
            Assert.False(increase.IsEffectivelyEnabled);
            Click(increase);
            Assert.Equal(5m, number.Value);
            Click(decrease);
            Click(decrease);
            Assert.Equal(1m, number.Value);
            Assert.False(decrease.IsEffectivelyEnabled);

            window.RequestedThemeVariant = ThemeVariant.Dark;
            var presenter = decrease.GetVisualDescendants().OfType<ContentPresenter>()
                .Single(p => p.Name == "PART_ContentPresenter");
            Assert.Equal(0, Assert.IsAssignableFrom<ISolidColorBrush>(presenter.Background).Color.A);
            Assert.True(Assert.IsType<PathIcon>(decrease.Content).Opacity < 1);
            number.IsEnabled = false;
            Click(increase);
            Assert.Equal(1m, number.Value);
        });
    }

    [AvaloniaFact]
    public void SegmentListNavigatesByKeyboardAndNumberSupportsUnits()
    {
        var segments = new Segmented { ItemsSource = new[] { "A", "B", "C" }, SelectedIndex = 0 };
        var number = new NumberInput { Minimum = 1, Maximum = 5, Increment = 1, Value = 2, Unit = "m" };
        Show(new StackPanel { Children = { segments, number } }, window =>
        {
            Assert.True(segments.ContainerFromIndex(0)!.Focus());
            Press(window, PhysicalKey.ArrowRight);
            Assert.Equal(1, segments.SelectedIndex);
            Press(window, PhysicalKey.End);
            Assert.Equal(2, segments.SelectedIndex);
            Press(window, PhysicalKey.ArrowRight);
            Assert.Equal(0, segments.SelectedIndex);
            Assert.True(number.ClipValueToMinMax);
            Assert.Equal("m", Assert.IsType<TextBlock>(number.InnerRightContent).Text);
        });
    }
}
