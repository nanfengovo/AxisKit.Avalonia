using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using AxisKit.Core.Agents.Messaging;

namespace AxisKit.Avalonia.Agents;

/// <summary>Native, inert Markdown subset. Defer parsing until the stream closes.</summary>
public sealed class MarkdownMessage : UserControl
{
    public static readonly StyledProperty<string> TextProperty = AvaloniaProperty.Register<MarkdownMessage, string>(nameof(Text), "");
    public static readonly StyledProperty<bool> IsStreamingProperty = AvaloniaProperty.Register<MarkdownMessage, bool>(nameof(IsStreaming));
    public string Text { get => GetValue(TextProperty); set => SetValue(TextProperty, value); }
    public bool IsStreaming { get => GetValue(IsStreamingProperty); set => SetValue(IsStreamingProperty, value); }

    private readonly SelectableTextBlock _stream = new() { FontSize = 14, TextWrapping = TextWrapping.Wrap, LineHeight = 23 };
    private readonly StackPanel _blocks = new() { Spacing = 9 };
    public MarkdownMessage() => Content = _blocks;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != TextProperty && change.Property != IsStreamingProperty) return;
        var text = Text ?? "";
        _blocks.Children.Clear();
        if (IsStreaming || text.Length > MarkdownDocument.MaxLength)
        {
            _stream.Text = text;
            if (Content != _stream) Content = _stream;
            return;
        }
        Content = _blocks;
        _stream.Text = null;
        var budget = 768;
        foreach (var block in MarkdownDocument.Parse(text))
        {
            Control body = block.Kind switch
            {
                MessageBlockKind.Code when budget >= 128 => Code(block, ref budget),
                MessageBlockKind.Table => Table(block.Text, ref budget),
                MessageBlockKind.Heading => Rich(block.Text, ref budget, true, Math.Max(14, 20 - block.Level)),
                MessageBlockKind.ListItem => AgentLayout.Row("Auto,*", AgentLayout.Label("•"), Rich(block.Text, ref budget)),
                MessageBlockKind.Quote => Box(Rich(block.Text, ref budget), true),
                MessageBlockKind.Equation => Box(Rich("$" + block.Text + "$", ref budget), false),
                _ => Rich(block.Text, ref budget)
            };
            _blocks.Children.Add(body);
        }
    }

    private static CodeBlock Code(MessageBlock block, ref int budget)
    {
        budget -= 128;
        return new CodeBlock { Language = block.Language, Text = block.Text };
    }

    private static Border Box(Control content, bool quote)
    {
        var box = new Border
        {
            Child = content, Padding = new Thickness(12, 8), CornerRadius = new CornerRadius(5),
            BorderThickness = quote ? new Thickness(3, 0, 0, 0) : default
        };
        box.Bind(Border.BackgroundProperty, box.GetResourceObservable("AxisSubtle"));
        box.Bind(Border.BorderBrushProperty, box.GetResourceObservable("AxisFieldStroke"));
        return box;
    }

    private static Control Table(string text, ref int budget)
    {
        var rows = text.Split('\n');
        var grid = new Grid();
        for (var row = 0; row < rows.Length; row++)
        {
            if (row == 1) continue;
            var values = MarkdownDocument.SplitColumns(rows[row]);
            grid.RowDefinitions.Add(new RowDefinition(GridLength.Auto));
            for (var col = 0; col < values.Length; col++)
            {
                if (row == 0) grid.ColumnDefinitions.Add(new ColumnDefinition(GridLength.Star));
                var cell = new Border
                {
                    Child = Rich(values[col], ref budget, row == 0, 13), Padding = new Thickness(10, 5),
                    BorderThickness = new Thickness(0, 0, 0, 1)
                };
                if (row == 0) cell.Bind(Border.BackgroundProperty, cell.GetResourceObservable("AxisSubtle"));
                cell.Bind(Border.BorderBrushProperty, cell.GetResourceObservable("AxisStroke"));
                Grid.SetRow(cell, grid.RowDefinitions.Count - 1);
                Grid.SetColumn(cell, col);
                grid.Children.Add(cell);
            }
        }
        return grid;
    }

    private static SelectableTextBlock Rich(string text, ref int budget, bool strong = false, int size = 14)
    {
        var block = new SelectableTextBlock
        {
            FontSize = size, FontWeight = strong ? FontWeight.SemiBold : FontWeight.Normal,
            LineHeight = size + 9, TextWrapping = TextWrapping.Wrap
        };
        var cursor = 0;
        while (budget > 0 && cursor < text.Length)
        {
            var offset = text.AsSpan(cursor).IndexOfAny('*', '`', '$');
            if (offset == -1) break;
            var start = cursor + offset;
            var marker = text[start] == '*' && start + 1 < text.Length && text[start + 1] == '*' ? "**" : text[start].ToString();
            var end = text.IndexOf(marker, start + marker.Length, StringComparison.Ordinal);
            if (end < 0) break;
            if (start > cursor) block.Inlines!.Add(new Run(text[cursor..start]));
            var content = text[(start + marker.Length)..end];
            var run = new Run(marker == "$" ? Formula(content) : content);
            if (marker == "**") run.FontWeight = FontWeight.Bold;
            else if (marker == "*") run.FontStyle = FontStyle.Italic;
            else
            {
                run.FontFamily = "Menlo, Consolas, monospace";
                run.Bind(TextElement.ForegroundProperty, block.GetResourceObservable("AxisCodeKeyword"));
            }
            block.Inlines!.Add(run);
            budget--;
            cursor = end + marker.Length;
        }
        if (cursor < text.Length) block.Inlines!.Add(new Run(text[cursor..]));
        return block;
    }

    private static string Formula(string raw) => raw.Replace(@"\times", "×").Replace(@"\div", "÷")
        .Replace(@"\leq", "≤").Replace(@"\geq", "≥").Replace(@"\sqrt", "√").Replace(@"\pi", "π")
        .Replace(@"\Delta", "Δ").Replace("^{2}", "²").Replace("^{3}", "³").Replace("^2", "²").Replace("^3", "³");
}
