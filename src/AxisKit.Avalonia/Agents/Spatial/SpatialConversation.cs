using Avalonia;
using Avalonia.Controls;
using AxisKit.Avalonia.Controls;
using AxisKit.Core.Agents;
using AxisKit.Core.Agents.Hosting;
using static AxisKit.Avalonia.Agents.AgentLayout;

namespace AxisKit.Avalonia.Agents;

/// <summary>Provides typed scene references to a multi-turn conversation without serializing the scene.</summary>
public sealed class SpatialConversation : SpatialPanel
{
    public static readonly StyledProperty<AgentConversation?> ConversationProperty =
        AvaloniaProperty.Register<SpatialConversation, AgentConversation?>(nameof(Conversation));

    public AgentConversation? Conversation { get => GetValue(ConversationProperty); set => SetValue(ConversationProperty, value); }
    public AgentChatView Chat { get; } = new();
    private readonly ActionButton _add = Action("@ 加入对话", ButtonKind.Text, Glyph.Plus);
    private readonly TextBlock _selection = Label("", true);

    public SpatialConversation()
    {
        var header = Row("*,Auto", _selection, _add);
        var root = new Grid { RowDefinitions = new("Auto,*"), RowSpacing = 8 };
        Grid.SetRow(Chat, 1);
        root.Children.AddRange([header, Chat]);
        Content = root;
        Chat.Bind(AgentChatView.ConversationProperty, this.GetObservable(ConversationProperty));
        _add.Click += (_, _) =>
        {
            if (Context?.Selection is { } selected) Context.Reference(selected);
        };
        Refresh();
    }

    protected override void Mention(AgentEntity entity) => Chat.Composer.Mention(entity);

    protected override void ResetContext() => Chat.Composer.Clear();

    protected override void Refresh()
    {
        _selection.Text = Context?.Anchor is { } current ? $"当前选择   /   {current.Label}" : "尚未选择对象";
        _add.IsEnabled = Context?.Selection != null;
        if (Context == null)
            Chat.Composer.Entities = [];
        else if (!Chat.Composer.Entities.SequenceEqual(Context.Entities))
            Chat.Composer.Entities = Context.Entities;
    }
}
