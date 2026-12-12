namespace AxisKit.Core.Feedback;

public enum PromptKind { Dialog, Drawer }

/// <summary>
/// A single decision shared by buttons, keyboard cancellation and teardown.
/// Stale responses can only complete their original prompt, never a newer one.
/// </summary>
public sealed class Prompt
{
    private readonly TaskCompletionSource<bool> _answer =
        new(TaskCreationOptions.RunContinuationsAsynchronously);

    public Prompt(PromptKind kind, string title, string confirmText, string cancelText)
    {
        if (!Enum.IsDefined(kind)) throw new ArgumentOutOfRangeException(nameof(kind));
        ArgumentException.ThrowIfNullOrWhiteSpace(title);
        ArgumentException.ThrowIfNullOrWhiteSpace(confirmText);
        ArgumentException.ThrowIfNullOrWhiteSpace(cancelText);

        Kind = kind;
        Title = title;
        ConfirmText = confirmText;
        CancelText = cancelText;
    }

    public PromptKind Kind { get; }
    public string Title { get; }
    public string ConfirmText { get; }
    public string CancelText { get; }
    public Task<bool> Result => _answer.Task;
    public bool Confirm() => _answer.TrySetResult(true);
    public bool Cancel() => _answer.TrySetResult(false);
}
