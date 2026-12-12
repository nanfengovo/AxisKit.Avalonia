using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Layout;
using AxisKit.Avalonia.Controls;
using AxisKit.Core.Agents;

namespace AxisKit.Avalonia.Agents;

public sealed partial class AgentComposer : UserControl
{
    public static readonly StyledProperty<string> TextProperty =
        AvaloniaProperty.Register<AgentComposer, string>(nameof(Text), "", defaultBindingMode: BindingMode.TwoWay);
    public static readonly StyledProperty<bool> IsRunningProperty =
        AvaloniaProperty.Register<AgentComposer, bool>(nameof(IsRunning), defaultBindingMode: BindingMode.TwoWay);
    public static readonly StyledProperty<IReadOnlyList<AgentEntity>> EntitiesProperty =
        AvaloniaProperty.Register<AgentComposer, IReadOnlyList<AgentEntity>>(nameof(Entities), Array.Empty<AgentEntity>());
    public static readonly StyledProperty<IReadOnlyList<string>> CommandsProperty =
        AvaloniaProperty.Register<AgentComposer, IReadOnlyList<string>>(nameof(Commands), Array.Empty<string>());

    public string Text { get => GetValue(TextProperty); set => SetValue(TextProperty, value); }
    public bool IsRunning { get => GetValue(IsRunningProperty); set => SetValue(IsRunningProperty, value); }
    public IReadOnlyList<AgentEntity> Entities { get => GetValue(EntitiesProperty); set => SetValue(EntitiesProperty, value); }
    public IReadOnlyList<string> Commands { get => GetValue(CommandsProperty); set => SetValue(CommandsProperty, value); }
    public IReadOnlyList<AgentEntity> Mentions => _draft.Mentions;

    public event EventHandler<AgentPrompt>? Submitted;
    public event EventHandler? StopRequested;

    private readonly AgentDraft _draft = new();
    private bool _hadCandidates;
    private IReadOnlyList<AgentSuggestion> _matches = [];
    private int _index;

    public AgentComposer()
    {
        InitializeComponent();
        Editor.PropertyChanged += (_, e) =>
        {
            if (e.Property == TextBox.TextProperty)
                SetCurrentValue(TextProperty, Editor.Text ?? "");
            if (e.Property == TextBox.CaretIndexProperty) Suggest();
        };
        Editor.AddHandler(KeyDownEvent, OnEditorKey, RoutingStrategies.Tunnel);
        AddReference.Click += (_, _) => Insert("@");
        AddCommand.Click += (_, _) => Insert("/");
        Submit.Click += (_, _) =>
        {
            if (IsRunning)
            {
                SetCurrentValue(IsRunningProperty, false);
                StopRequested?.Invoke(this, EventArgs.Empty);
            }
            else Send();
        };
        UpdateButtons();
    }

    public void Clear()
    {
        _draft.Clear();
        Chips.Children.Clear();
        Chips.IsVisible = false;
        SetCurrentValue(TextProperty, "");
        HideSuggestions();
    }

    public void Mention(AgentEntity entity)
    {
        ReconcileMentions();
        if (Entities.Count != 0)
        {
            if (Entities.FirstOrDefault(item => item.Id == entity.Id) is not { } current) return;
            entity = current;
        }
        if (!_draft.Mention(entity)) return;
        AddChip(entity);
        HideSuggestions();
    }

    // A non-empty list scopes references to current IDs. On transition to manual mode,
    // clear previously scoped chips before accepting new host-provided references.
    private void ReconcileMentions()
    {
        var check = _hadCandidates || Entities.Count > 0;
        _hadCandidates = Entities.Count > 0;
        if (!check || _draft.Mentions.Count == 0) return;
        var next = _draft.Mentions.Select(old => Entities.FirstOrDefault(item => item.Id == old.Id))
            .OfType<AgentEntity>().ToArray();
        if (_draft.Mentions.SequenceEqual(next)) return;
        _draft.Clear();
        Chips.Children.Clear();
        Chips.IsVisible = false;
        foreach (var item in next)
            if (_draft.Mention(item)) AddChip(item);
    }

    private void AddChip(AgentEntity entity)
    {
        var chip = new ActionButton
        {
            Content = "@" + entity.Label, Icon = Glyph.Close, Size = ControlSize.Small,
            Kind = ButtonKind.Subtle, Margin = new Thickness(0, 2, 5, 2)
        };
        AutomationProperties.SetName(chip, $"移除引用 {entity.Label}");
        ToolTip.SetTip(chip, entity.Id);
        chip.Click += (_, _) =>
        {
            if (chip.Parent != Chips) return;
            _draft.Remove(entity.Id);
            Chips.Children.Remove(chip);
            Chips.IsVisible = Chips.Children.Count > 0;
            Editor.Focus();
        };
        Chips.Children.Add(chip);
        Chips.IsVisible = true;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (Editor == null) return;
        if (change.Property == TextProperty)
        {
            if (Editor.Text != Text) Editor.Text = Text;
            Suggest();
        }
        if (change.Property == CommandsProperty || change.Property == EntitiesProperty)
        {
            if (change.Property == EntitiesProperty) ReconcileMentions();
            Suggest();
            UpdateButtons();
        }
        if (change.Property == IsRunningProperty || change.Property == TextProperty) UpdateButtons();
    }

    private void UpdateButtons()
    {
        Submit.IsEnabled = IsRunning || !string.IsNullOrWhiteSpace(Text);
        Submit.Icon = IsRunning ? Glyph.Stop : Glyph.Send;
        Submit.Content = IsRunning ? "停止" : "发送";
        AddReference.IsEnabled = Entities.Count != 0;
        AddCommand.IsEnabled = Commands.Count != 0;
    }

    private void Send()
    {
        if (IsRunning || string.IsNullOrWhiteSpace(Text)) return;
        // A host may have edited a mutable list in place without replacing the property.
        ReconcileMentions();
        var prompt = new AgentPrompt(Text.Trim(), _draft.Mentions);
        Clear();
        SetCurrentValue(IsRunningProperty, true);
        Submitted?.Invoke(this, prompt);
    }

    private void Insert(string prefix)
    {
        Editor.Focus();
        var text = Text ?? "";
        SetCurrentValue(TextProperty, text + (text.Length > 0 && !char.IsWhiteSpace(text[^1]) ? " " : "") + prefix);
        Editor.CaretIndex = Editor.Text?.Length ?? 0;
        Suggest();
    }

    private void OnEditorKey(object? sender, KeyEventArgs args)
    {
        if (args.KeyModifiers != KeyModifiers.None) return;
        if (_matches.Count > 0 && args.Key is Key.Up or Key.Down)
        {
            _index = (_index + _matches.Count + (args.Key == Key.Down ? 1 : -1)) % _matches.Count;
            Highlight();
        }
        else if (_matches.Count > 0 && args.Key is Key.Enter or Key.Tab) Choose(_matches[_index]);
        else if (_matches.Count > 0 && args.Key == Key.Escape) HideSuggestions();
        else if (args.Key == Key.Enter) Send();
        else return;
        args.Handled = true;
    }

    private void HideSuggestions()
    {
        _matches = [];
        Suggestions.Children.Clear();
        Suggestions.IsVisible = false;
    }

    private void Suggest()
    {
        HideSuggestions();
        _matches = _draft.Suggest(Text ?? "", Editor.CaretIndex, Entities, Commands);
        _index = 0;
        foreach (var match in _matches)
        {
            var button = new ActionButton
            {
                Content = match.Label, HorizontalAlignment = HorizontalAlignment.Stretch,
                HorizontalContentAlignment = HorizontalAlignment.Left, Size = ControlSize.Small
            };
            button.Click += (_, _) => Choose(match);
            Suggestions.Children.Add(button);
        }
        Suggestions.IsVisible = _matches.Count > 0;
        Highlight();
    }

    private void Highlight()
    {
        for (var i = 0; i < Suggestions.Children.Count; i++)
            ((ActionButton)Suggestions.Children[i]).Kind = i == _index ? ButtonKind.Subtle : ButtonKind.Text;
    }

    private void Choose(AgentSuggestion item)
    {
        if (!_matches.Contains(item)) return;
        var replacement = item.Entity == null ? item.Label + " " : "";
        SetCurrentValue(TextProperty, Text[..item.Start] + replacement + Text[item.End..]);
        if (item.Entity != null) Mention(item.Entity);
        Editor.Focus();
        Editor.CaretIndex = item.Start + replacement.Length;
        HideSuggestions();
    }
}
