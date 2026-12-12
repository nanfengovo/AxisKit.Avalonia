using System.Collections.Specialized;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Data;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using AxisKit.Core.Forms;

namespace AxisKit.Avalonia.Forms;

/// <summary>Single selection over local strings. Typing only changes the filter until a choice is committed.</summary>
public sealed partial class SearchSelect : TemplatedControl
{
    public static readonly StyledProperty<IEnumerable<string>?> ItemsSourceProperty =
        AvaloniaProperty.Register<SearchSelect, IEnumerable<string>?>(nameof(ItemsSource));
    public static readonly StyledProperty<string?> SelectedItemProperty =
        AvaloniaProperty.Register<SearchSelect, string?>(nameof(SelectedItem), defaultBindingMode: BindingMode.TwoWay);
    public static readonly StyledProperty<string?> PlaceholderProperty =
        AvaloniaProperty.Register<SearchSelect, string?>(nameof(Placeholder), "请选择");
    public static readonly StyledProperty<string?> EmptyTextProperty =
        AvaloniaProperty.Register<SearchSelect, string?>(nameof(EmptyText), "未找到匹配项");
    public static readonly StyledProperty<bool> AllowClearProperty =
        AvaloniaProperty.Register<SearchSelect, bool>(nameof(AllowClear), true);

    public IEnumerable<string>? ItemsSource { get => GetValue(ItemsSourceProperty); set => SetValue(ItemsSourceProperty, value); }
    public string? SelectedItem { get => GetValue(SelectedItemProperty); set => SetValue(SelectedItemProperty, value); }
    public string? Placeholder { get => GetValue(PlaceholderProperty); set => SetValue(PlaceholderProperty, value); }
    public string? EmptyText { get => GetValue(EmptyTextProperty); set => SetValue(EmptyTextProperty, value); }
    public bool AllowClear { get => GetValue(AllowClearProperty); set => SetValue(AllowClearProperty, value); }
    public bool IsDropDownOpen => _popup?.IsOpen == true;
    public event EventHandler? SelectionChanged;

    private readonly OptionSearch _options = new();
    private Input? _input;
    private Button? _toggle;
    private Popup? _popup;
    private ListBox? _list;
    private TextBlock? _empty;
    private bool _syncing;
    private INotifyCollectionChanged? _source;

    public SearchSelect()
    {
        AddHandler(KeyDownEvent, HandleKeys, RoutingStrategies.Tunnel);
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        if (_input != null)
        {
            _input.PropertyChanged -= EditorChanged;
            _input.Cleared -= Cleared;
            _input.RemoveHandler(PointerPressedEvent, EditorPressed);
        }
        if (_toggle != null) _toggle.Click -= Toggle;
        if (_list != null) _list.Tapped -= TappedOption;
        if (_popup != null)
        {
            Close();
            _popup.Closed -= Closed;
        }

        _input = e.NameScope.Get<Input>("PART_Input");
        _toggle = e.NameScope.Get<Button>("PART_Toggle");
        _popup = e.NameScope.Get<Popup>("PART_Popup");
        _list = e.NameScope.Get<ListBox>("PART_List");
        _empty = e.NameScope.Get<TextBlock>("PART_Empty");
        _input.PropertyChanged += EditorChanged;
        _input.Cleared += Cleared;
        _input.AddHandler(PointerPressedEvent, EditorPressed, RoutingStrategies.Tunnel);
        _toggle.Click += Toggle;
        _list.Tapped += TappedOption;
        _popup.Closed += Closed;
        _popup.PlacementTarget = _input;
        SyncText();
        SyncAutomation();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        Reload();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        Close();
        Listen(null);
        base.OnDetachedFromVisualTree(e);
    }

    private void Listen(INotifyCollectionChanged? source)
    {
        if (_source == source) return;
        if (_source != null) _source.CollectionChanged -= CollectionChanged;
        _source = source;
        if (_source != null) _source.CollectionChanged += CollectionChanged;
    }

    private void CollectionChanged(object? sender, NotifyCollectionChangedEventArgs e) => Reload();

    private void Reload()
    {
        if (this.IsAttachedToVisualTree())
            Listen(ItemsSource as INotifyCollectionChanged);
        _options.SetOptions(ItemsSource);
        if (SelectedItem != null && !_options.Contains(SelectedItem))
            SetCurrentValue(SelectedItemProperty, null);
        if (IsDropDownOpen)
            Show(_input?.Text);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ItemsSourceProperty)
            Reload();
        else if (change.Property == SelectedItemProperty)
        {
            SyncText();
            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }
        else if (change.Property == AutomationProperties.NameProperty || change.Property == PlaceholderProperty ||
                 change.Property == AutomationProperties.HelpTextProperty || change.Property == AutomationProperties.IsRequiredForFormProperty)
            SyncAutomation();
        else if (change.Property == IsEffectivelyEnabledProperty && !IsEffectivelyEnabled)
            Close();
    }

    private void SyncAutomation()
    {
        if (_input == null) return;
        AutomationProperties.SetName(_input, AutomationProperties.GetName(this) ?? Placeholder ?? "");
        AutomationProperties.SetHelpText(_input, AutomationProperties.GetHelpText(this) ?? "");
        AutomationProperties.SetIsRequiredForForm(_input, AutomationProperties.GetIsRequiredForForm(this));
    }

    private void SyncText()
    {
        if (_input == null) return;
        _syncing = true;
        try { _input.Text = SelectedItem ?? ""; }
        finally { _syncing = false; }
    }
}
