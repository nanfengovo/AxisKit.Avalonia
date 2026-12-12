using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;

namespace AxisKit.Avalonia.Forms;

public sealed partial class SearchSelect
{
    public void Open()
    {
        if (_input == null || !IsEffectivelyEnabled || !this.IsAttachedToVisualTree()) return;
        _input.Focus();
        _input.SelectAll();
        Show(null);
    }

    public void Close()
    {
        if (_popup != null) _popup.IsOpen = false;
        SyncText();
    }

    public void ClearSelection()
    {
        SetCurrentValue(SelectedItemProperty, null);
        Close();
    }

    protected override void OnGotFocus(GotFocusEventArgs e)
    {
        base.OnGotFocus(e);
        if (e.Source == this)
            _input?.Focus();
    }

    private void Show(string? filter)
    {
        if (_popup == null || _list == null || _empty == null || !this.IsAttachedToVisualTree()) return;
        _options.Filter(filter, filter == null ? SelectedItem : null);
        _empty.IsVisible = _options.Matches.IsEmpty;
        _list.IsVisible = !_empty.IsVisible;
        _list.ItemsSource = _options.Matches;
        _popup.Width = Math.Max(120, Bounds.Width);
        _popup.IsOpen = true;
        PseudoClasses.Set(":open", true);
        UpdateHighlight();
    }

    private void UpdateHighlight()
    {
        if (_list == null) return;
        _list.SelectedIndex = _options.HighlightedIndex;
        if (_list.SelectedIndex >= 0)
            _list.ScrollIntoView(_list.SelectedIndex);
    }

    private void Commit(string? option)
    {
        if (option == null) return;
        SetCurrentValue(SelectedItemProperty, option);
        Close();
        _input?.Focus();
        _input?.SelectAll();
    }

    private void Closed(object? sender, EventArgs args)
    {
        PseudoClasses.Set(":open", false);
        SyncText();
    }

    private void Toggle(object? sender, RoutedEventArgs args)
    {
        if (IsDropDownOpen) Close();
        else Open();
    }

    private void Cleared(object? sender, EventArgs args) => ClearSelection();

    private void EditorChanged(object? sender, AvaloniaPropertyChangedEventArgs args)
    {
        if (!_syncing && args.Property == TextBox.TextProperty && _input?.IsFocused == true)
            Show(_input.Text);
    }

    private void EditorPressed(object? sender, PointerPressedEventArgs args)
    {
        if (args.Source is not Visual source || source.FindAncestorOfType<Button>(true) != null) return;
        if (!IsDropDownOpen)
        {
            Open();
            args.Handled = true;
        }
    }

    private void TappedOption(object? sender, TappedEventArgs args)
    {
        if (args.Source is Visual source && source.FindAncestorOfType<ListBoxItem>(true) is { } item)
            Commit(item.Content as string);
    }

    private void HandleKeys(object? sender, KeyEventArgs args)
    {
        if (args.Handled || args.KeyModifiers != KeyModifiers.None) return;
        switch (args.Key)
        {
            case Key.Down:
            case Key.Up:
                var open = IsDropDownOpen;
                if (!open) Open();
                if (open || args.Key == Key.Up && SelectedItem == null)
                    _options.Move(args.Key == Key.Down ? 1 : -1);
                UpdateHighlight();
                break;
            case Key.Enter when IsDropDownOpen:
                Commit(_options.Highlighted);
                break;
            case Key.Escape when IsDropDownOpen:
                Close();
                break;
            case Key.Tab when IsDropDownOpen:
                Close();
                return;
            default:
                return;
        }
        args.Handled = true;
    }
}
