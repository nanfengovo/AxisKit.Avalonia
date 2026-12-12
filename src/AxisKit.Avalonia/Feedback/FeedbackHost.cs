using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Presenters;
using Avalonia.Controls.Primitives;
using Avalonia.Input;
using Avalonia.Threading;
using AxisKit.Core.Feedback;

namespace AxisKit.Avalonia.Feedback;

/// <summary>
/// A window-local, non-blocking prompt and message layer. Call on the UI thread.
/// Only one decision can be pending per host. Cancellation always resolves to false.
/// </summary>
public sealed partial class FeedbackHost : ContentControl
{
    private ContentPresenter? _presenter;
    private Grid? _overlay;
    private Prompt? _prompt;
    private PromptView? _view;
    private IInputElement? _previousFocus;
    private CancellationTokenRegistration _cancellation;

    public bool IsPromptOpen => _prompt != null;

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        Close(false, restoreFocus: false);
        ResetMessages();
        base.OnApplyTemplate(e);
        _presenter = e.NameScope.Find<ContentPresenter>("PART_ContentPresenter");
        _overlay = e.NameScope.Find<Grid>("PART_Overlay");
        _messages = e.NameScope.Find<StackPanel>("PART_Messages");
    }

    public Task<bool> ShowDialogAsync(string title, object content,
        string confirmText = "确定", string cancelText = "取消", CancellationToken cancellationToken = default) =>
        Show(new Prompt(PromptKind.Dialog, title, confirmText, cancelText), content, cancellationToken);

    public Task<bool> ShowDrawerAsync(string title, object content,
        string confirmText = "确定", string cancelText = "取消", CancellationToken cancellationToken = default) =>
        Show(new Prompt(PromptKind.Drawer, title, confirmText, cancelText), content, cancellationToken);

    public void CancelPrompt()
    {
        VerifyAccess();
        Close(false);
    }

    private Task<bool> Show(Prompt prompt, object content, CancellationToken ct)
    {
        VerifyAccess();
        ArgumentNullException.ThrowIfNull(content);
        if (_prompt != null) throw new InvalidOperationException("A prompt is already open on this host.");
        if (TopLevel.GetTopLevel(this) is not { } top || _presenter == null || _overlay == null)
            throw new InvalidOperationException("Attach the host and apply the AxisKit theme before opening a prompt.");
        if (content is Control { Parent: not null })
            throw new ArgumentException("The prompt content already has a parent.", nameof(content));
        if (ct.IsCancellationRequested) return Task.FromResult(false);

        var view = new PromptView();
        view.Open(prompt, content, Bounds.Size, confirm =>
        {
            if (_prompt == prompt) Close(confirm);
        });
        _previousFocus = top.FocusManager?.GetFocusedElement();
        _prompt = prompt;
        _view = view;
        ResetMessages();
        _presenter.IsEnabled = false;
        _overlay.Children.Add(view);
        _overlay.IsVisible = true;
        _cancellation = ct.Register(() => Dispatcher.UIThread.Post(() =>
        {
            if (_prompt == prompt) Close(false);
        }));
        view.FocusCancel();
        return prompt.Result;
    }

    private void Close(bool confirmed, bool restoreFocus = true)
    {
        if (_prompt is not { } prompt) return;
        _prompt = null;
        _cancellation.Dispose();
        _view!.ReleaseContent();
        _overlay!.Children.Clear();
        _overlay.IsVisible = false;
        _view = null;
        _presenter!.IsEnabled = true;
        var previous = _previousFocus;
        _previousFocus = null;
        if (restoreFocus) previous?.Focus(NavigationMethod.Tab);
        if (confirmed) prompt.Confirm();
        else prompt.Cancel();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (_prompt != null && e.Key == Key.Escape)
        {
            Close(false);
            e.Handled = true;
            return;
        }
        base.OnKeyDown(e);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Close(false, restoreFocus: false);
        ResetMessages();
        base.OnDetachedFromVisualTree(e);
    }
}
