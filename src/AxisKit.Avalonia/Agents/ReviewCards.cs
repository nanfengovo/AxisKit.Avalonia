using System.Globalization;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using AxisKit.Avalonia.Controls;
using AxisKit.Core.Agents;

namespace AxisKit.Avalonia.Agents;

/// <summary>Local catalog renderer. Invocations are routed by the owning A2UiView.</summary>
public abstract class ReviewCard : Decorator
{
    public ActionButton Trigger { get; }
    public virtual string? ProposedValue => null;

    private protected ReviewCard(ReviewNode node, string category, string label, Glyph icon, Control body)
    {
        Trigger = AgentLayout.Action(label, ButtonKind.Text, Glyph.ArrowRight);
        Trigger.HorizontalAlignment = HorizontalAlignment.Left;
        AutomationProperties.SetName(Trigger, $"{label} · {node.Title}");
        var header = AgentLayout.Row("16,*,Auto", new LineIcon { NameKey = icon, Width = 16, Height = 16 },
            AgentLayout.Label(node.Title, strong: true), AgentLayout.Label(category, true));
        var panel = new StackPanel { Spacing = 10, Children = { header, body, Trigger } };
        Child = AgentLayout.Panel(panel);
    }
}

public sealed class MetricDiffCard(ReviewNode.Metric metric)
    : ReviewCard(metric, "指标对照", "查看依据", Glyph.Pulse, Compare(metric))
{
    private static Control Compare(ReviewNode.Metric metric)
    {
        var values = AgentLayout.Row("*,16,*", AgentLayout.Label(metric.Before, true),
            new LineIcon { NameKey = Glyph.ArrowRight, Width = 15, Height = 15 },
            new TextBlock { Text = metric.After, FontWeight = FontWeight.SemiBold, FontSize = 20, TextWrapping = TextWrapping.Wrap });
        // Only derive a relative change for two finite, equally labelled samples with a positive baseline.
        static bool Read(string text, out double value, out string unit)
        {
            var fields = text.Split(' ', 2, StringSplitOptions.TrimEntries);
            unit = fields.Length == 2 ? fields[1] : "";
            return double.TryParse(fields[0], NumberStyles.Float, CultureInfo.InvariantCulture, out value)
                && double.IsFinite(value);
        }
        if (!Read(metric.Before, out var first, out var unit) || !Read(metric.After, out var last, out var other)
            || unit != other || first <= 0) return values;
        double percent = (last / first - 1) * 100;
        if (!double.IsFinite(percent) || Math.Abs(percent) > 99999) return values;
        var delta = AgentLayout.Label(percent.ToString("+0.0;-0.0;0.0", CultureInfo.InvariantCulture) + "%", strong: true);
        var chart = new TrendPlot { Values = new[] { first, last }, Unit = unit, Height = 29 };
        AutomationProperties.SetName(chart, $"前后对照 {metric.Before} → {metric.After}");
        return new StackPanel { Spacing = 6, Children = { values, AgentLayout.Row("*,Auto", chart, delta) } };
    }
}

public sealed class CitationCard(ReviewNode.Citation citation) : ReviewCard(citation, "证据", "定位日志", Glyph.List,
    AgentLayout.Label(citation.Excerpt));

public sealed class EntityActionCard(ReviewNode.Entity entity) : ReviewCard(entity, "场景实体", "定位并引用", Glyph.Cube,
    AgentLayout.Label(entity.Summary));

public sealed class ParameterPatchCard : ReviewCard
{
    private readonly TextBox _edit;
    public override string? ProposedValue => _edit.Text?.Trim();

    public ParameterPatchCard(ReviewNode.Patch patch) : this(patch, new TextBox
    {
        Text = patch.After, MaxLength = 96, MinWidth = 52, MinHeight = 30, Padding = new Thickness(7, 4)
    }) { }

    private ParameterPatchCard(ReviewNode.Patch patch, TextBox edit)
        : base(patch, "修订草案", "提交审阅", Glyph.Edit, AgentLayout.Row("*,16,1.2*",
            AgentLayout.Label(patch.Before, true), new LineIcon { NameKey = Glyph.ArrowRight, Width = 15, Height = 15 }, edit))
    {
        _edit = edit;
        AutomationProperties.SetName(edit, $"修订 {patch.Title}");
        void Validate() => Trigger.IsEnabled = ProposedValue is { Length: > 0 and <= 96 } value && value != patch.Before;
        edit.TextChanged += (_, _) => Validate();
        Validate();
    }
}
