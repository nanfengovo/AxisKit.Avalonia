using Avalonia;
using Avalonia.Controls;
using Avalonia.VisualTree;
using AxisKit.Avalonia.Controls;
using AxisKit.Core;
using AxisKit.Core.Agents;

namespace AxisKit.Avalonia.Agents;

/// <summary>Raises a single local decision. No tool is invoked, even on a read-only request.</summary>
public sealed class ToolApprovalCard : Decorator
{
    public static readonly StyledProperty<ToolReview?> ReviewProperty =
        AvaloniaProperty.Register<ToolApprovalCard, ToolReview?>(nameof(Review));
    public ToolReview? Review { get => GetValue(ReviewProperty); set => SetValue(ReviewProperty, value); }
    public event EventHandler<ToolDecision>? Decided;

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == ReviewProperty) Refresh();
    }

    private void Refresh()
    {
        if (Review is not { } review) { Child = null; return; }
        var read = review.Risk == ToolRisk.ReadOnly;
        var high = review.Risk == ToolRisk.High;
        var badge = new StatusBadge
        {
            Content = read ? "只读" : high ? "高风险" : "写入",
            Tone = read ? Tone.Neutral : high ? Tone.Error : Tone.Warning
        };
        var details = new StackPanel { IsVisible = !read, Spacing = 9 };
        var toggle = AgentLayout.Action("展开", ButtonKind.Text);
        toggle.IsVisible = read;
        toggle.Click += (_, _) =>
        {
            details.IsVisible = !details.IsVisible;
            toggle.Content = details.IsVisible ? "收起" : "展开";
        };
        var header = AgentLayout.Row("Auto,*,Auto", badge, AgentLayout.Label(review.ToolName, strong: true), toggle);
        details.Children.Add(AgentLayout.Label(review.Summary));
        if (review.Changes.Length > 0) details.Children.Add(new ParamDiff { Changes = review.Changes });
        if (!read && review.Decision == null)
        {
            var confirm = new CheckBox { Content = "我已核对操作范围及影响", IsVisible = high };
            var allow = AgentLayout.Action("允许一次", high ? ButtonKind.Danger : ButtonKind.Primary, Glyph.Check);
            allow.IsEnabled = !high;
            confirm.IsCheckedChanged += (_, _) => allow.IsEnabled = !high || confirm.IsChecked == true;
            var deny = AgentLayout.Action("拒绝");
            void Respond(AgentChoice choice)
            {
                if (!this.IsAttachedToVisualTree() || Review != review || !review.Decide(choice, confirm.IsChecked == true)) return;
                Refresh();
                Decided?.Invoke(this, review.Decision!);
            }
            allow.Click += (_, _) => Respond(AgentChoice.Approve);
            deny.Click += (_, _) => Respond(AgentChoice.Deny);
            details.Children.Add(confirm);
            details.Children.Add(AgentLayout.Row("Auto,Auto,*", allow, deny));
        }
        else if (review.Decision != null)
        {
            details.IsVisible = true;
            toggle.Content = "收起";
            details.Children.Add(AgentLayout.Label(review.Decision.Choice switch
            {
                AgentChoice.Approve => "已允许本次调用",
                AgentChoice.Deny => "已拒绝本次调用",
                _ => "已取消"
            }, true));
        }
        Child = AgentLayout.Panel(new StackPanel { Spacing = 9, Children = { header, details } });
    }
}
