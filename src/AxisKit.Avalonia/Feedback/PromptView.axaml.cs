using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Layout;
using Avalonia.Media;
using AxisKit.Core.Feedback;

namespace AxisKit.Avalonia.Feedback;

/// <summary>Presentation shared by the dialog and drawer. Owned by FeedbackHost.</summary>
public sealed partial class PromptView : Grid
{
    private bool _isDrawer;

    public PromptView()
    {
        InitializeComponent();
        SizeChanged += (_, e) => Fit(e.NewSize);
    }

    internal void Open(Prompt prompt, object content, Size available, Action<bool> decide)
    {
        _isDrawer = prompt.Kind == PromptKind.Drawer;
        if (_isDrawer)
        {
            Surface.HorizontalAlignment = HorizontalAlignment.Right;
            Surface.VerticalAlignment = VerticalAlignment.Stretch;
            Surface.CornerRadius = new CornerRadius(0);
            Surface.BorderThickness = new Thickness(1, 0, 0, 0);
        }
        Fit(available);
        Heading.Text = prompt.Title;
        AutomationProperties.SetName(this, prompt.Title);
        Body.Content = content is string text
            ? new SelectableTextBlock { Text = text, TextWrapping = TextWrapping.Wrap, LineHeight = 22 }
            : content;
        Cancel.Content = prompt.CancelText;
        Confirm.Content = prompt.ConfirmText;
        Cancel.Click += (_, _) => decide(false);
        Confirm.Click += (_, _) => decide(true);
    }

    private void Fit(Size area)
    {
        Surface.Width = Math.Min(_isDrawer ? 400 : 440, Math.Max(0, area.Width - (_isDrawer ? 0 : 32)));
        Surface.MaxHeight = Math.Max(0, area.Height - (_isDrawer ? 0 : 32));
    }

    internal void FocusCancel() => Cancel.Focus(NavigationMethod.Tab);
    internal void ReleaseContent() => Body.Content = null;
}
