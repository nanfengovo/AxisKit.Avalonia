using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AxisKit.Avalonia.Controls;
using AxisKit.Core.Agents;
using AxisKit.Core.Agents.Hosting;

namespace AxisKit.Avalonia.Agents;

/// <summary>Conversation surface with native Markdown rendering. The host owns the conversation and its lifetime.</summary>
public sealed partial class AgentChatView : UserControl
{
    public static readonly StyledProperty<AgentConversation?> ConversationProperty =
        AvaloniaProperty.Register<AgentChatView, AgentConversation?>(nameof(Conversation));
    public static readonly StyledProperty<AgentCapability?> CapabilityProperty =
        AvaloniaProperty.Register<AgentChatView, AgentCapability?>(nameof(Capability));

    public AgentConversation? Conversation { get => GetValue(ConversationProperty); set => SetValue(ConversationProperty, value); }
    public AgentCapability? Capability { get => GetValue(CapabilityProperty); set => SetValue(CapabilityProperty, value); }
    public AgentComposer Composer => Editor;
    public SpatialPrompts Prompts => Suggestions;
    /// <summary>Optional host actions replace the built-in copy-only footer.</summary>
    public event EventHandler<TurnActionRequest>? ActionRequested;

    private AgentConversation? _observed;
    private bool _follow = true;
    private bool _pending;
    private string? _first;
    private string? _last;
    private TurnRow? _row;

    public AgentChatView()
    {
        InitializeComponent();
        Editor.Submitted += Send;
        Editor.StopRequested += (_, _) => Conversation?.Stop();
        Suggestions.Invoked += (_, prompt) =>
        {
            var draft = Editor.Text;
            Editor.Text = string.IsNullOrWhiteSpace(draft) ? prompt.Text : draft + "\n" + prompt.Text;
            if (prompt.Entity != null && Editor.Mentions.Count == 0) Editor.Mention(prompt.Entity);
        };
        Latest.Click += (_, _) => { _follow = true; History.ScrollToEnd(); Latest.IsVisible = false; };
        History.ScrollChanged += (_, args) =>
        {
            // Reflow can clamp the offset while a new response grows. Only a user's
            // upward scroll at a stable layout should suspend automatic following.
            var nearEnd = History.Extent.Height - History.Viewport.Height - History.Offset.Y < 24;
            var resized = args.ExtentDelta.Y != 0 || args.ViewportDelta.Y != 0;
            if (nearEnd) _follow = true;
            else if (!resized && args.OffsetDelta.Y < 0) _follow = false;
            Latest.IsVisible = !_follow;
            if (resized && _follow && !nearEnd) ScheduleFollow();
        };
        AttachedToVisualTree += (_, _) => Observe(Conversation);
        DetachedFromVisualTree += (_, _) => Observe(null);
        Refresh();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ConversationProperty)
        {
            Editor.Clear();
            if (this.IsAttachedToVisualTree()) Observe(Conversation);
        }
        if (change.Property == CapabilityProperty) UpdateContext();
    }

    private void Observe(AgentConversation? conversation)
    {
        if (_observed != null) _observed.Changed -= Changed;
        _observed = conversation;
        if (_observed != null) _observed.Changed += Changed;
        Rows.Children.Clear();
        _first = _last = null;
        _row = null;
        _follow = true;
        Latest.IsVisible = false;
        Refresh();
    }

    private async void Send(object? sender, AgentPrompt prompt)
    {
        if (_observed is not { } conversation) return;
        _follow = true;
        try { await conversation.SendAsync(prompt, Capability); }
        catch (Exception error) when (error is ArgumentException or InvalidOperationException)
        {
            if (conversation != _observed) return;
            Editor.Text = prompt.Text;
            foreach (var entity in prompt.Entities) Editor.Mention(entity);
            ContextLine.Text = "发送未开始，请检查能力来源和当前会话。";
        }
        finally { if (conversation == _observed) Editor.IsRunning = conversation.IsRunning; }
    }

    private void Changed(object? sender, EventArgs e)
    {
        if (sender == _observed) Refresh();
    }

    private void UpdateContext()
    {
        ContextLine.Text = Capability is { } item
            ? $"{AgentCapabilityPicker.Category(item.Kind)}   /   {item.Source}   /   {item.Title}"
            : "普通对话";
    }

    private void Refresh()
    {
        Editor.IsEnabled = _observed != null;
        Editor.IsRunning = _observed?.IsRunning == true;
        UpdateContext();
        var turns = _observed?.Turns;
        Empty.IsVisible = turns == null || turns.Count == 0;
        if (turns == null || turns.Count == 0) return;
        if (_first != turns[0].RunId)
        {
            Rows.Children.Clear();
            _first = turns[0].RunId;
            _last = null;
        }
        if (_last != turns[^1].RunId)
        {
            foreach (var turn in turns.Skip(Rows.Children.Count))
            {
                _row = new TurnRow(turn, this);
                Rows.Children.Add(_row);
                _last = turn.RunId;
            }
        }
        _row?.Update(turns[^1]);
        ScheduleFollow();
    }

    private void ScheduleFollow()
    {
        if (!_follow || _pending) return;
        _pending = true;
        Dispatcher.UIThread.Post(() =>
        {
            _pending = false;
            if (_follow && _observed != null) History.ScrollToEnd();
        }, DispatcherPriority.Loaded);
    }

    private sealed class TurnRow : StackPanel
    {
        private readonly MarkdownMessage _reply = new();
        private readonly MessageActions? _actions;
        private readonly TextBlock _status = AgentLayout.Label("", true);
        private readonly ActionButton _copy = AgentLayout.Action("复制", ButtonKind.Text, Glyph.Copy);

        public TurnRow(AgentTurn turn, AgentChatView owner)
        {
            Spacing = 12;
            var body = new StackPanel { Spacing = 4 };
            if (turn.Prompt.Entities.Count > 0)
                body.Children.Add(AgentLayout.Label(string.Join("  ", turn.Prompt.Entities.Select(e => "@" + e.Label)), true));
            body.Children.Add(Message(turn.Prompt.Text));
            var bubble = new Border
            {
                CornerRadius = new CornerRadius(12, 12, 3, 12), Padding = new Thickness(14, 10),
                HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(32, 0, 0, 0), Child = body
            };
            bubble.Bind(Border.BackgroundProperty, bubble.GetResourceObservable("AxisSubtle"));
            Children.Add(bubble);
            var icon = new LineIcon { NameKey = Glyph.Spark, Width = 16, Height = 16 };
            icon.Bind(LineIcon.ForegroundProperty, icon.GetResourceObservable("AxisText"));
            var label = turn.Capability is { } c
                ? $"{AgentCapabilityPicker.Category(c.Kind)} · {c.Title}  /  {c.Source}" : "Agent";
            var title = AgentLayout.Label(label, strong: true);
            title.MaxLines = 1;
            title.TextTrimming = TextTrimming.CharacterEllipsis;
            ToolTip.SetTip(title, label);
            Children.Add(AgentLayout.Row("Auto,*,Auto", icon, title, _copy));
            AutomationProperties.SetLiveSetting(_status, global::Avalonia.Automation.AutomationLiveSetting.Polite);
            Children.Add(_reply);
            Children.Add(_status);
            _copy.Click += async (_, _) => await CodeBlock.CopyAsync(_copy, _reply.Text);
            if (owner.ActionRequested != null)
            {
                _actions = new MessageActions { MessageId = turn.RunId };
                _actions.Requested += (_, request) =>
                {
                    var current = owner._observed?.Turns.Find(t => t.RunId == request.MessageId);
                    if (current != null) owner.ActionRequested?.Invoke(owner, new(current, request));
                };
                Children.Add(_actions);
            }
            Update(turn);
        }

        private static SelectableTextBlock Message(string text) =>
            new() { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 14, LineHeight = 23 };

        public void Update(AgentTurn turn)
        {
            _reply.IsStreaming = turn.Status == AgentTurnStatus.Running;
            _reply.Text = turn.Text;
            _reply.IsVisible = turn.Text.Length > 0;
            var ready = _reply.IsVisible && turn.Status != AgentTurnStatus.Running;
            _copy.IsVisible = ready && _actions == null;
            if (_actions != null)
            {
                _actions.IsVisible = ready;
                _actions.Text = turn.Text;
            }
            _status.Text = turn.Status switch
            {
                AgentTurnStatus.Running => turn.Steps.LastOrDefault()?.Name ?? "正在生成…",
                AgentTurnStatus.Cancelled => "已停止接收",
                AgentTurnStatus.Failed => "本轮未完成 · " + turn.Error,
                _ => turn.Steps.Count == 0 ? "" : string.Join("   ›   ", turn.Steps.Select(s => s.Name))
            };
            _status.IsVisible = _status.Text.Length > 0;
        }
    }
}
