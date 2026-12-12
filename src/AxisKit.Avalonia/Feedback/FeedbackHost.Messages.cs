using Avalonia;
using Avalonia.Controls;
using Avalonia.Threading;
using Avalonia.Media;
using Avalonia.Media.Transformation;
using AxisKit.Core;
using AxisKit.Core.Feedback;

namespace AxisKit.Avalonia.Feedback;

public sealed partial class FeedbackHost
{
    private StackPanel? _messages;
    private readonly MessageQueue _queue = new();
    private IDisposable? _wake;
    private bool _rendering;

    /// <summary>Shows a temporary message without moving focus. Pauses on hover or keyboard focus.</summary>
    public long ShowMessage(string text, Tone tone = Tone.Info, TimeSpan? duration = null)
    {
        VerifyAccess();
        // A pending dialog may finish while its window is tearing down.
        if (TopLevel.GetTopLevel(this) == null) return 0;
        if (_messages == null)
            throw new InvalidOperationException("Attach the host and apply the AxisKit theme before showing a message.");
        var message = _queue.Add(text, tone, duration);
        UpdateMessages();
        return message.Id;
    }

    public void DismissMessage(long id)
    {
        VerifyAccess();
        if (_queue.Dismiss(id)) UpdateMessages();
    }

    public static readonly StyledProperty<Thickness> MessageInsetProperty =
        AvaloniaProperty.Register<FeedbackHost, Thickness>(nameof(MessageInset), new Thickness(18, 18, 20, 12));

    /// <summary>Reserved space around the notification stack, e.g. for a window toolbar.</summary>
    public Thickness MessageInset
    {
        get => GetValue(MessageInsetProperty);
        set => SetValue(MessageInsetProperty, value);
    }

    public void ClearMessages()
    {
        VerifyAccess();
        ResetMessages();
    }

    private void ResetMessages()
    {
        _wake?.Dispose();
        _wake = null;
        _queue.Clear();
        _messages?.Children.Clear();
    }

    private void UpdateMessages()
    {
        if (_rendering || _messages is null) return;
        _rendering = true;
        try
        {
            _wake?.Dispose();
            var next = _queue.Expire();
            var items = _queue.Items;
            var views = _messages.Children.OfType<Alert>().ToArray();
            foreach (var view in views)
                if (!items.Any(item => Equals(view.Tag, item.Id))) _messages.Children.Remove(view);
            foreach (var item in items)
                if (!views.Any(view => Equals(view.Tag, item.Id))) _messages.Children.Add(CreateMessage(item));

            // Keep every close control accessible when the stack contracts.
            for (int i = 0; i < _messages.Children.Count; i++)
            {
                var view = _messages.Children[i];
                int depth = _messages.IsPointerOver || _messages.IsKeyboardFocusWithin ? 0 : _messages.Children.Count - i - 1;
                view.RenderTransform = TransformOperationsForDepth(depth);
                view.Opacity = 1 - .07 * depth;
            }
            _wake = next is TimeSpan delay
                ? DispatcherTimer.RunOnce(UpdateMessages, TimeSpan.FromMilliseconds(
                    Math.Clamp(Math.Ceiling(delay.TotalMilliseconds), 1, int.MaxValue)))
                : null;
        }
        finally { _rendering = false; }
    }

    private static ITransform TransformOperationsForDepth(int depth) =>
        TransformOperations.Parse(depth switch { 0 => "scale(1)", 1 => "scale(0.97)", _ => "scale(0.94)" });

    private Alert CreateMessage(Message message)
    {
        var view = new Alert { Classes = { "toast" }, Title = message.Text, Tone = message.Tone, IsClosable = true, Tag = message.Id };
        view.Closed += (_, _) => DismissMessage(message.Id);
        view.PropertyChanged += (_, e) =>
        {
            if (e.Property != IsPointerOverProperty && e.Property != IsKeyboardFocusWithinProperty) return;
            if (view.IsPointerOver || view.IsKeyboardFocusWithin) _queue.Pause(message.Id);
            else _queue.Resume(message.Id);
            UpdateMessages();
        };
        return view;
    }
}
