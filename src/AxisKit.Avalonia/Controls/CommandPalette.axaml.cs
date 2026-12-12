using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using AxisKit.Core;

namespace AxisKit.Avalonia.Controls;

/// <summary>Keyboard and pointer command picker. The host owns commands and their side effects.</summary>
public sealed partial class CommandPalette : UserControl
{
    private NavigationState? _state;
    private IInputElement? _previous;
    public event EventHandler<string>? Invoked;
    public event EventHandler? Closed;

    public CommandPalette()
    {
        InitializeComponent();
        Query.TextChanged += (_, _) => Update();
        Mask.PointerPressed += (_, _) => Close();
        Results.AddHandler(PointerReleasedEvent, (_, e) =>
        {
            if (e.InitialPressMouseButton == MouseButton.Left && e.Source is Visual v &&
                v.FindAncestorOfType<ListBoxItem>(includeSelf: true)?.DataContext is NavRow row)
                Commit(row);
        }, RoutingStrategies.Bubble, handledEventsToo: true);
        AddHandler(KeyDownEvent, OnKey, RoutingStrategies.Tunnel);
    }

    public void Open(IEnumerable<NavItem> commands)
    {
        if (IsVisible) return;
        _previous = TopLevel.GetTopLevel(this)?.FocusManager?.GetFocusedElement();
        _state = new NavigationState(commands);
        Query.Text = "";
        IsVisible = true;
        Update();
        UpdateLayout();
        Query.Focus(NavigationMethod.Tab);
    }

    public void Close()
    {
        if (!IsVisible) return;
        IsVisible = false;
        _state = null;
        Closed?.Invoke(this, EventArgs.Empty);
        _previous?.Focus();
        _previous = null;
    }

    private void Update()
    {
        if (_state is null) return;
        _state.Filter(Query.Text);
        Results.ItemsSource = _state.Visible;
        NoResults.IsVisible = _state.Visible.Count == 0;
        Results.SelectedIndex = NoResults.IsVisible ? -1 : 0;
        if (!NoResults.IsVisible) Results.ScrollIntoView(0);
    }

    private void OnKey(object? sender, KeyEventArgs e)
    {
        if (e.Key == Key.Escape) Close();
        else if (e.Key == Key.Enter && Results.SelectedItem is NavRow row) Commit(row);
        else if ((e.Key == Key.Up || e.Key == Key.Down) && Results.ItemCount > 0)
        {
            Results.SelectedIndex = (Results.SelectedIndex + Results.ItemCount + (e.Key == Key.Down ? 1 : -1)) % Results.ItemCount;
            Results.ScrollIntoView(Results.SelectedIndex);
        }
        else return;
        e.Handled = true;
    }

    private void Commit(NavRow item)
    {
        Close();
        Invoked?.Invoke(this, item.Item.Key);
    }
}
