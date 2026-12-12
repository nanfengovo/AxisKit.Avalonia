using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using AxisKit.Avalonia.Controls;
using AxisKit.Avalonia.Feedback;
using AxisKit.Core;
using AxisKit.Core.Agents;
using AxisKit.Core.Agents.Tools;
using static AxisKit.Avalonia.Agents.AgentLayout;

namespace AxisKit.Avalonia.Agents;

/// <summary>Use ShowAsync for a modal, or embed the same immutable preview in a host-owned overlay.</summary>
public sealed class PermissionDialog : UserControl
{
    public ToolRequest Request { get; }
    private readonly CheckBox _remember = new() { Content = "本次会话允许相同参数的只读请求" };
    private readonly CheckBox _acknowledge = new() { Content = "已核对目标、参数及高风险影响" };
    public PermissionScope Scope => Request.Tool.Risk == ToolRisk.ReadOnly && _remember.IsChecked == true
        ? PermissionScope.Session : PermissionScope.Once;
    public bool Acknowledged => _acknowledge.IsChecked == true;

    public PermissionDialog(ToolRequest request)
    {
        Request = request;
        var tool = request.Tool;
        _remember.IsVisible = tool.Risk == ToolRisk.ReadOnly;
        _acknowledge.IsVisible = tool.Risk == ToolRisk.High;
        var args = new SelectableTextBlock { Text = request.ArgumentsJson, TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 16, 0) };
        Content = new StackPanel
        {
            Spacing = 10,
            Children =
            {
                Row("*,Auto", Label($"{tool.Source}   /   {tool.Name}", strong: true), RiskBadge(tool.Risk)),
                Label("即将提交的参数", true), Panel(new ScrollViewer { Content = args, MaxHeight = 165 }),
                Label("授权只记录本地决定，执行结果由宿主返回。", true), _remember, _acknowledge
            }
        };
    }

    internal static StatusBadge RiskBadge(ToolRisk risk) => new()
    {
        Content = risk == ToolRisk.ReadOnly ? "只读" : risk == ToolRisk.Write ? "写入" : "高风险",
        Tone = risk == ToolRisk.ReadOnly ? Tone.Neutral : risk == ToolRisk.Write ? Tone.Warning : Tone.Error
    };

    public static async Task<bool> ShowAsync(FeedbackHost host, ToolRequest request, PermissionPolicy policy,
        CancellationToken cancellationToken = default)
    {
        if (cancellationToken.IsCancellationRequested || host.IsPromptOpen) return false;
        if (policy.Allows(request)) return true;
        var preview = new PermissionDialog(request);
        if (!await host.ShowDialogAsync("核对工具权限", preview, "允许", "拒绝", cancellationToken)
            || cancellationToken.IsCancellationRequested) return false;
        return policy.Decide(request, preview.Scope, preview.Acknowledged);
    }
}
