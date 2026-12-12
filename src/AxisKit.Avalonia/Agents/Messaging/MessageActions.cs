using Avalonia;
using Avalonia.Controls;
using AxisKit.Avalonia.Controls;
using AxisKit.Core.Agents.Hosting;

namespace AxisKit.Avalonia.Agents;

public enum MessageActionKind { Edit, Regenerate, Quote, Branch, Helpful, Unhelpful, ClearFeedback }
public sealed record MessageActionRequest(MessageActionKind Kind, string MessageId, string Text);
public sealed record TurnActionRequest(AgentTurn Turn, MessageActionRequest Request);

/// <summary>Copy is local. All other actions report explicit user intent to the host.</summary>
public sealed class MessageActions : WrapPanel
{
    public static readonly StyledProperty<string> TextProperty = AvaloniaProperty.Register<MessageActions, string>(nameof(Text), "");
    public static readonly StyledProperty<string> MessageIdProperty = AvaloniaProperty.Register<MessageActions, string>(nameof(MessageId), "");
    public string Text { get => GetValue(TextProperty); set => SetValue(TextProperty, value); }
    public string MessageId { get => GetValue(MessageIdProperty); set => SetValue(MessageIdProperty, value); }
    public event EventHandler<MessageActionRequest>? Requested;
    public MessageActionKind? Feedback { get; private set; }

    private readonly ActionButton _positive;
    private readonly ActionButton _negative;

    public MessageActions()
    {
        var copy = AgentLayout.Action("复制", ButtonKind.Text, Glyph.Copy);
        copy.Click += async (_, _) => await CodeBlock.CopyAsync(copy, Text);
        Children.Add(copy);
        Add("引用", MessageActionKind.Quote);
        Add("编辑", MessageActionKind.Edit);
        Add("重新生成", MessageActionKind.Regenerate);
        Add("分支", MessageActionKind.Branch);
        _positive = Add("有用", MessageActionKind.Helpful);
        _negative = Add("无用", MessageActionKind.Unhelpful);
    }

    private ActionButton Add(string title, MessageActionKind kind)
    {
        var button = AgentLayout.Action(title, ButtonKind.Text);
        button.Click += (_, _) =>
        {
            var selected = kind;
            if (kind is MessageActionKind.Helpful or MessageActionKind.Unhelpful)
            {
                SetFeedback(Feedback == kind ? null : kind);
                selected = Feedback ?? MessageActionKind.ClearFeedback;
            }
            Requested?.Invoke(this, new(selected, MessageId, Text));
        };
        Children.Add(button);
        return button;
    }

    private void SetFeedback(MessageActionKind? kind)
    {
        Feedback = kind;
        _positive.Kind = kind == MessageActionKind.Helpful ? ButtonKind.Subtle : ButtonKind.Text;
        _negative.Kind = kind == MessageActionKind.Unhelpful ? ButtonKind.Subtle : ButtonKind.Text;
        _positive.Icon = kind == MessageActionKind.Helpful ? Glyph.Check : Glyph.None;
        _negative.Icon = kind == MessageActionKind.Unhelpful ? Glyph.Check : Glyph.None;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == MessageIdProperty) SetFeedback(null);
    }
}
