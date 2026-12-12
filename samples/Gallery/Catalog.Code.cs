using System.Text.RegularExpressions;
using Avalonia;
using Avalonia.Animation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Media;
using AxisKit.Avalonia.Controls;

namespace Gallery;

public partial class CatalogView
{
    [GeneratedRegex("""("[^"\n]*")|(</?[\w:]+|\b(?:new|var|await|return|true|false|async)\b)|([\w:]+(?=\s*=))""")]
    private static partial Regex SnippetTokens();

    private static SelectableTextBlock SourceText(string text)
    {
        var output = new SelectableTextBlock
        {
            FontFamily = "Menlo, Consolas, monospace", FontSize = 12, LineHeight = 21, TextWrapping = TextWrapping.Wrap
        };
        var cursor = 0;
        foreach (Match match in SnippetTokens().Matches(text))
        {
            if (match.Index > cursor) output.Inlines!.Add(new Run(text[cursor..match.Index]));
            var run = new Run(match.Value);
            string key = match.Groups[1].Success ? "AxisSuccess" : match.Groups[2].Success ? "AxisCodeKeyword" : "AxisWarning";
            run.Bind(TextElement.ForegroundProperty, output.GetResourceObservable(key));
            output.Inlines!.Add(run);
            cursor = match.Index + match.Length;
        }
        if (cursor < text.Length) output.Inlines!.Add(new Run(text[cursor..]));
        return output;
    }

    private static void ToggleSource(ActionButton button, Border panel)
    {
        bool expand = panel.MaxHeight == 0;
        button.Content = expand ? "收起" : "代码";
        panel.MaxHeight = expand ? 288 : 0;
        panel.Opacity = expand ? 1 : 0;
        panel.IsHitTestVisible = expand;
    }

    private static Transitions CodeTransitions() =>
    [
        new DoubleTransition { Property = MaxHeightProperty, Duration = TimeSpan.FromMilliseconds(180) },
        new DoubleTransition { Property = OpacityProperty, Duration = TimeSpan.FromMilliseconds(160) }
    ];
}
