using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using AxisKit.Core.Forms;

namespace AxisKit.Avalonia.Forms;

public enum FormLabelPlacement { Top, Left }

/// <summary>Label, validation and help for one editor. A bound Error takes precedence over local validation.</summary>
public sealed class FormField : ContentControl
{
    public static readonly StyledProperty<FormLabelPlacement> LabelPlacementProperty =
        AvaloniaProperty.Register<FormField, FormLabelPlacement>(nameof(LabelPlacement), FormLabelPlacement.Top);
    public static readonly StyledProperty<double> LabelWidthProperty =
        AvaloniaProperty.Register<FormField, double>(nameof(LabelWidth), 84, validate: width => double.IsFinite(width) && width > 0);
    public static readonly StyledProperty<string?> LabelProperty =
        AvaloniaProperty.Register<FormField, string?>(nameof(Label));
    public static readonly StyledProperty<string?> ErrorProperty =
        AvaloniaProperty.Register<FormField, string?>(nameof(Error));
    public static readonly StyledProperty<string?> HelpProperty =
        AvaloniaProperty.Register<FormField, string?>(nameof(Help));
    public static readonly StyledProperty<bool> IsRequiredProperty =
        AvaloniaProperty.Register<FormField, bool>(nameof(IsRequired));
    public static readonly StyledProperty<string> RequiredMessageProperty =
        AvaloniaProperty.Register<FormField, string>(nameof(RequiredMessage), "此项为必填项");
    public static readonly StyledProperty<bool> ValidateOnLostFocusProperty =
        AvaloniaProperty.Register<FormField, bool>(nameof(ValidateOnLostFocus), true);
    public static readonly StyledProperty<FieldRule<object?>?> ValidatorProperty =
        AvaloniaProperty.Register<FormField, FieldRule<object?>?>(nameof(Validator));
    public static readonly StyledProperty<Func<object?, CancellationToken, Task<string?>>?> AsyncValidatorProperty =
        AvaloniaProperty.Register<FormField, Func<object?, CancellationToken, Task<string?>>?>(nameof(AsyncValidator));
    public static readonly DirectProperty<FormField, string?> FeedbackProperty =
        AvaloniaProperty.RegisterDirect<FormField, string?>(nameof(Feedback), field => field.Feedback);

    public FormLabelPlacement LabelPlacement { get => GetValue(LabelPlacementProperty); set => SetValue(LabelPlacementProperty, value); }
    /// <summary>Width in DIPs of the left caption column, including the gap before the editor.</summary>
    public double LabelWidth { get => GetValue(LabelWidthProperty); set => SetValue(LabelWidthProperty, value); }
    public string? Label { get => GetValue(LabelProperty); set => SetValue(LabelProperty, value); }
    public string? Error { get => GetValue(ErrorProperty); set => SetValue(ErrorProperty, value); }
    public string? Help { get => GetValue(HelpProperty); set => SetValue(HelpProperty, value); }
    public bool IsRequired { get => GetValue(IsRequiredProperty); set => SetValue(IsRequiredProperty, value); }
    public string RequiredMessage { get => GetValue(RequiredMessageProperty); set => SetValue(RequiredMessageProperty, value); }
    public bool ValidateOnLostFocus { get => GetValue(ValidateOnLostFocusProperty); set => SetValue(ValidateOnLostFocusProperty, value); }
    public FieldRule<object?>? Validator { get => GetValue(ValidatorProperty); set => SetValue(ValidatorProperty, value); }
    public Func<object?, CancellationToken, Task<string?>>? AsyncValidator
    {
        get => GetValue(AsyncValidatorProperty);
        set => SetValue(AsyncValidatorProperty, value);
    }
    public string? Feedback => _feedback;
    public bool IsValidating => _pending != null;
    private CancellationTokenSource? _pending;

    private string? _feedback;
    private string? _validationError;
    private bool _validated;
    private bool _attached;
    private Label? _label;
    private Control? _editor;
    private readonly List<IDisposable> _bindings = [];

    private object? CurrentValue() => Content switch
    {
        TextBox text => text.Text,
        SearchSelect search => search.SelectedItem,
        NumericUpDown number => number.Value,
        SelectingItemsControl list => list.SelectedItem,
        ToggleButton toggle => toggle.IsChecked,
        _ => Content
    };

    public bool Validate() => Validate(CurrentValue());

    /// <summary>Run local checks first. Input changes, reset or a newer call invalidate a pending result.</summary>
    public async Task<bool> ValidateAsync(CancellationToken cancellationToken = default)
    {
        var value = CurrentValue();
        if (!Validate(value) || cancellationToken.IsCancellationRequested) return false;
        if (AsyncValidator is not { } validate) return true;

        using var request = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        _pending = request;
        UpdateFeedback();
        try
        {
            var error = await validate(value, request.Token);
            if (_pending != request || request.IsCancellationRequested || !Equals(value, CurrentValue()))
                return false;
            _validationError = error;
            return !HasError;
        }
        catch (OperationCanceledException) when (request.IsCancellationRequested)
        {
            return false;
        }
        finally
        {
            if (_pending == request)
            {
                _pending = null;
                UpdateFeedback();
            }
        }
    }

    private void CancelPending()
    {
        var previous = _pending;
        _pending = null;
        previous?.Cancel();
    }

    public bool Validate(object? value)
    {
        CancelPending();
        _validated = true;
        _validationError = IsRequired ? FieldRules.Required(RequiredMessage)(value) : null;
        _validationError ??= Validator?.Invoke(value);
        UpdateFeedback();
        return !HasError;
    }

    public void ResetValidation()
    {
        CancelPending();
        _validated = false;
        _validationError = null;
        UpdateFeedback();
    }

    private bool HasError => !string.IsNullOrEmpty(Error) || !string.IsNullOrEmpty(_validationError);

    private void UpdateFeedback()
    {
        var error = !string.IsNullOrEmpty(Error) ? Error : _validationError;
        SetAndRaise(FeedbackProperty, ref _feedback, HasError ? error : IsValidating ? "正在校验…" : Help);
        PseudoClasses.Set(":invalid", HasError);
    }

    protected override void OnApplyTemplate(TemplateAppliedEventArgs e)
    {
        base.OnApplyTemplate(e);
        _label = e.NameScope.Find<Label>("PART_Label");
        AttachEditor();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        _attached = true;
        AttachEditor();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _attached = false;
        CancelPending();
        UpdateFeedback();
        AttachEditor();
        base.OnDetachedFromVisualTree(e);
    }

    private void AttachEditor()
    {
        if (_editor != null)
            _editor.PropertyChanged -= EditorChanged;
        foreach (var binding in _bindings)
            binding.Dispose();
        _bindings.Clear();
        _editor = _attached ? Content as Control : null;
        if (_label != null)
            _label.Target = _editor;
        if (_editor == null)
            return;

        _editor.PropertyChanged += EditorChanged;
        if (!_editor.IsSet(AutomationProperties.NameProperty))
            _bindings.Add(_editor.Bind(AutomationProperties.NameProperty, this.GetObservable(LabelProperty)));
        if (!_editor.IsSet(AutomationProperties.HelpTextProperty))
            _bindings.Add(_editor.Bind(AutomationProperties.HelpTextProperty, this.GetObservable(FeedbackProperty)));
        _bindings.Add(_editor.Bind(AutomationProperties.IsRequiredForFormProperty, this.GetObservable(IsRequiredProperty)));
    }

    private void EditorChanged(object? sender, AvaloniaPropertyChangedEventArgs e)
    {
        if (!_validated)
            return;
        if (e.Property == TextBox.TextProperty || e.Property == NumericUpDown.ValueProperty ||
            e.Property == SearchSelect.SelectedItemProperty || e.Property == SelectingItemsControl.SelectedItemProperty ||
            e.Property == ToggleButton.IsCheckedProperty)
            Validate();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ContentProperty)
        {
            ResetValidation();
            AttachEditor();
        }
        else if (change.Property == ErrorProperty || change.Property == HelpProperty)
            UpdateFeedback();
        else if (change.Property == AsyncValidatorProperty && _validated)
            Validate();
        else if (_attached && change.Property == IsKeyboardFocusWithinProperty && ValidateOnLostFocus &&
                 !IsKeyboardFocusWithin && Content is not SearchSelect { IsDropDownOpen: true })
            Validate();
        else if (_validated && (change.Property == IsRequiredProperty || change.Property == ValidatorProperty ||
                                change.Property == RequiredMessageProperty))
            Validate();
    }
}
