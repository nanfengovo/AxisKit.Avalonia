using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.VisualTree;
using AxisKit.Core.Data;

namespace AxisKit.Avalonia.Data;

public partial class Pagination : UserControl
{
    public static readonly StyledProperty<PageState?> ModelProperty =
        AvaloniaProperty.Register<Pagination, PageState?>(nameof(Model));

    public PageState? Model
    {
        get => GetValue(ModelProperty);
        set => SetValue(ModelProperty, value);
    }

    public Pagination()
    {
        InitializeComponent();
        Previous.Click += (_, _) => Move(-1);
        Next.Click += (_, _) => Move(1);
        SizeChanged += (_, _) => Refresh();
        for (var i = 0; i < 5; i++)
        {
            var number = new Button();
            number.Click += (_, _) =>
            {
                if (Model is { } pages && number.Tag is int page)
                {
                    pages.Current = page;
                    FocusCurrent();
                }
            };
            Numbers.Children.Add(number);
        }
        Refresh();
    }

    protected override void OnAttachedToVisualTree(VisualTreeAttachmentEventArgs e)
    {
        base.OnAttachedToVisualTree(e);
        if (Model is { } model)
            model.Changed += OnChanged;
        Refresh();
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        if (Model is { } model)
            model.Changed -= OnChanged;
        base.OnDetachedFromVisualTree(e);
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != ModelProperty || Numbers is null)
            return;
        if (this.IsAttachedToVisualTree())
        {
            if (change.OldValue is PageState old)
                old.Changed -= OnChanged;
            if (Model is { } model)
                model.Changed += OnChanged;
        }
        Refresh();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (Model is not { } model || e.Handled)
            return;
        switch (e.Key)
        {
            case Key.Left: Move(-1); break;
            case Key.Right: Move(1); break;
            case Key.Home: model.Current = 1; break;
            case Key.End: model.Current = model.PageCount; break;
            default: return;
        }
        FocusCurrent();
        e.Handled = true;
    }

    private void FocusCurrent()
    {
        if (Numbers.IsVisible)
            Numbers.Children.OfType<Button>().FirstOrDefault(b => b.IsVisible && Equals(b.Tag, Model?.Current))?.Focus();
        else if (Next.IsEnabled)
            Next.Focus();
        else
            Previous.Focus();
    }

    private void Move(int delta)
    {
        if (Model is { } model && (delta < 0 ? model.HasPrevious : model.HasNext))
            model.Current += delta;
    }

    private void OnChanged(object? sender, EventArgs e) => Refresh();

    private void Refresh()
    {
        var count = Model?.PageCount ?? 1;
        var current = Model?.Current ?? 1;
        Previous.IsEnabled = Model?.HasPrevious == true;
        Next.IsEnabled = Model?.HasNext == true;
        Summary.Text = $"共 {Model?.TotalCount ?? 0} 条";
        Compact.Text = $"{current} / {count}";
        var digits = count.ToString().Length;
        var capacity = Bounds.Width >= 380 + Math.Max(0, digits - 3) * 40 ? 5 : 3;
        Compact.IsVisible = Bounds.Width < 270 + Math.Max(0, digits - 3) * 24;
        Numbers.IsVisible = !Compact.IsVisible;
        var start = Math.Clamp(current - capacity / 2, 1, Math.Max(1, count - capacity + 1));
        for (var i = 0; i < Numbers.Children.Count; i++)
        {
            var number = (Button)Numbers.Children[i];
            number.IsVisible = i < capacity && i <= count - start;
            if (!number.IsVisible)
                continue;
            var page = start + i;
            number.Tag = page;
            number.Content = page.ToString();
            number.Classes.Set("axis-page-current", current == page);
            AutomationProperties.SetName(number, page == current ? $"当前第 {page} 页，共 {count} 页" : $"第 {page} 页");
        }
    }
}
