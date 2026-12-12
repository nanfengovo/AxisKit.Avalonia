using System.Collections.Immutable;

namespace AxisKit.Core.Agents.Messaging;

public enum MessageBlockKind { Paragraph, Heading, Quote, Code, Table, Equation, ListItem }
public sealed record MessageBlock(MessageBlockKind Kind, string Text, string Language = "", int Level = 0);

/// <summary>A bounded Markdown subset. HTML, images and link targets always remain inert text.</summary>
public static class MarkdownDocument
{
    public const int MaxLength = 65536;
    public const int MaxBlocks = 96;
    public const int MaxCells = 128;

    public static ImmutableArray<MessageBlock> Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        if (text.Length > MaxLength) throw new ArgumentOutOfRangeException(nameof(text));
        var result = ImmutableArray.CreateBuilder<MessageBlock>();
        var lines = text.ReplaceLineEndings("\n").Split('\n');
        var start = 0;
        var cells = 0;

        for (var i = 0; i < lines.Length;)
        {
            if (string.IsNullOrWhiteSpace(lines[i])) { i++; continue; }
            if (result.Count >= MaxBlocks - 1)
            {
                result.Add(new(MessageBlockKind.Paragraph, Join(i, lines.Length)));
                break;
            }
            var line = lines[i];
            start = i++;
            if (line.StartsWith("```", StringComparison.Ordinal))
            {
                while (i < lines.Length && lines[i].Trim() != "```") i++;
                result.Add(new(MessageBlockKind.Code, Join(start + 1, i), line[3..].Trim()));
                if (i < lines.Length) i++;
            }
            else if (line.StartsWith("$$", StringComparison.Ordinal))
            {
                if (line.Length >= 4 && line.EndsWith("$$", StringComparison.Ordinal))
                    result.Add(new(MessageBlockKind.Equation, line[2..^2].Trim()));
                else if (line.Trim() == "$$")
                {
                    while (i < lines.Length && lines[i].Trim() != "$$") i++;
                    result.Add(new(MessageBlockKind.Equation, Join(start + 1, i)));
                    if (i < lines.Length) i++;
                }
                else result.Add(new(MessageBlockKind.Paragraph, line));
            }
            else if (Heading(line) is > 0 and var level)
                result.Add(new(MessageBlockKind.Heading, line[(level + 1)..], Level: level));
            else if (line.StartsWith("> ", StringComparison.Ordinal))
                result.Add(new(MessageBlockKind.Quote, line[2..]));
            else if (line.StartsWith("- ", StringComparison.Ordinal) || line.StartsWith("* ", StringComparison.Ordinal))
                result.Add(new(MessageBlockKind.ListItem, line[2..]));
            else if (TableStart(start))
            {
                i++;
                var columns = SplitColumns(line).Length;
                while (i < lines.Length && lines[i].Contains('|') && SplitColumns(lines[i]).Length == columns) i++;
                cells += columns * (i - start - 1);
                result.Add(new(cells <= MaxCells && columns <= 12 ? MessageBlockKind.Table : MessageBlockKind.Paragraph,
                    Join(start, i)));
            }
            else
            {
                while (i < lines.Length && !string.IsNullOrWhiteSpace(lines[i]) &&
                    !StartsBlock(lines[i]) && !TableStart(i)) i++;
                result.Add(new(MessageBlockKind.Paragraph, Join(start, i)));
            }
        }
        return result.ToImmutable();

        string Join(int from, int until) => string.Join("\n", lines, from, until - from);
        bool TableStart(int index)
        {
            if (index + 1 >= lines.Length || !lines[index].Contains('|') || !lines[index + 1].Contains('|')) return false;
            var cells = SplitColumns(lines[index + 1]);
            return cells.Length >= 2 && cells.All(x => x.Trim(':') is { Length: >= 3 } dashes && dashes.All(ch => ch == '-'))
                && cells.Length == SplitColumns(lines[index]).Length;
        }
    }

    public static string[] SplitColumns(string row) =>
        row.Trim().Trim('|').Split('|', StringSplitOptions.TrimEntries);

    private static int Heading(string line)
    {
        var index = line.IndexOf(' ');
        return index is > 0 and <= 6 && line.AsSpan(0, index).IndexOfAnyExcept('#') < 0 ? index : 0;
    }

    private static bool StartsBlock(string line) => Heading(line) > 0 ||
        line.StartsWith("```", StringComparison.Ordinal) || line.StartsWith("$$", StringComparison.Ordinal) ||
        line.StartsWith("> ", StringComparison.Ordinal) || line.StartsWith("- ", StringComparison.Ordinal) ||
        line.StartsWith("* ", StringComparison.Ordinal);
}
