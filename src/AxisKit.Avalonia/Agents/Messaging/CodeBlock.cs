using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Layout;
using Avalonia.Media;
using AxisKit.Avalonia.Controls;

namespace AxisKit.Avalonia.Agents;

/// <summary>Selectable, non-executable source with lightweight lexical highlighting.</summary>
public sealed class CodeBlock : UserControl
{
    public static readonly StyledProperty<string> TextProperty = AvaloniaProperty.Register<CodeBlock, string>(nameof(Text), "");
    public static readonly StyledProperty<string> LanguageProperty = AvaloniaProperty.Register<CodeBlock, string>(nameof(Language), "");
    public string Text { get => GetValue(TextProperty); set => SetValue(TextProperty, value); }
    public string Language { get => GetValue(LanguageProperty); set => SetValue(LanguageProperty, value); }

    private readonly TextBlock _title = AgentLayout.Label("代码", true, true);
    private readonly SelectableTextBlock _body = new()
    {
        FontFamily = "Menlo, Consolas, monospace", FontSize = 12, LineHeight = 21,
        TextWrapping = TextWrapping.Wrap, Margin = new Thickness(14, 10)
    };

    public CodeBlock()
    {
        _title.MaxLines = 1;
        _title.TextTrimming = TextTrimming.CharacterEllipsis;
        var scroll = new ScrollViewer { MaxHeight = 320, Content = _body };
        var copy = AgentLayout.Action("复制", ButtonKind.Text, Glyph.Copy);
        copy.Click += async (_, _) => await CopyAsync(copy, Text);
        var toggle = AgentLayout.Action("收起", ButtonKind.Text);
        toggle.Click += (_, _) =>
        {
            scroll.IsVisible = !scroll.IsVisible;
            toggle.Content = scroll.IsVisible ? "收起" : "展开";
        };
        var head = new Border
        {
            Padding = new Thickness(14, 5, 6, 5), BorderThickness = new Thickness(0, 0, 0, 1),
            Child = AgentLayout.Row("*,Auto,Auto", _title, toggle, copy)
        };
        head.Bind(Border.BorderBrushProperty, head.GetResourceObservable("AxisStroke"));
        var panel = new Border
        {
            CornerRadius = new CornerRadius(8), BorderThickness = new Thickness(1),
            Child = new StackPanel { Children = { head, scroll } }
        };
        panel.Bind(Border.BorderBrushProperty, panel.GetResourceObservable("AxisStroke"));
        panel.Bind(Border.BackgroundProperty, panel.GetResourceObservable("AxisSubtle"));
        Content = panel;
    }

    internal static async Task CopyAsync(ActionButton button, string text)
    {
        button.IsEnabled = false;
        try
        {
            var clipboard = TopLevel.GetTopLevel(button)?.Clipboard;
            if (clipboard == null) throw new InvalidOperationException();
            await clipboard.SetTextAsync(text);
            button.Icon = Glyph.Check;
            button.Content = "已复制";
        }
        catch (Exception) { button.Content = "复制失败"; }
        await Task.Delay(1200);
        button.Icon = Glyph.Copy;
        button.Content = "复制";
        button.IsEnabled = true;
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == LanguageProperty) _title.Text = string.IsNullOrWhiteSpace(Language) ? "代码" : Language;
        if (change.Property != TextProperty) return;
        _body.Inlines!.Clear();
        var text = Text ?? "";
        var i = 0;
        var plain = 0;
        while (i < text.Length && _body.Inlines.Count < 512)
        {
            var start = i;
            var first = text[i++];
            string? key = null;
            if (first is '"' or '\'')
            {
                while (i < text.Length && text[i] != '\n')
                {
                    var ch = text[i++];
                    if (ch == first) break;
                    if (ch == '\\' && i < text.Length) i++;
                }
                key = "AxisSuccess";
            }
            else if (first == '/' && i < text.Length && text[i] == '/')
            {
                while (i < text.Length && text[i] != '\n') i++;
                key = "AxisMuted";
            }
            else if (char.IsLetterOrDigit(first) || first == '_')
            {
                while (i < text.Length && (char.IsLetterOrDigit(text[i]) || text[i] == '_')) i++;
                if (char.IsDigit(first)) key = "AxisWarning";
                else if (text[start..i] is "new" or "public" or "using" or "static" or "var" or "string" or "int"
                    or "await" or "if" or "return" or "true" or "false" or "null" or "async" or "const"
                    or "function" or "class" or "def" or "import" || start > 0 && text[start - 1] == '<')
                    key = "AxisCodeKeyword";
            }
            if (key == null) continue;
            if (start > plain) _body.Inlines.Add(new Run(text[plain..start]));
            var run = new Run(text[start..i]);
            run.Bind(TextElement.ForegroundProperty, _body.GetResourceObservable(key));
            _body.Inlines.Add(run);
            plain = i;
        }
        if (plain < text.Length) _body.Inlines.Add(new Run(text[plain..]));
    }
}
