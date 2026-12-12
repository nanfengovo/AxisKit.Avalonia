using System.Buffers;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Unicode;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using AxisKit.Core.Agents;

namespace AxisKit.Avalonia.Agents;

/// <summary>Tool inspector owned by AgentActivityView. Changing the session creates fresh cards.</summary>
public sealed partial class AgentToolCard : UserControl
{
    private static readonly JsonWriterOptions WriterOptions = new()
    {
        Indented = true,
        Encoder = JavaScriptEncoder.Create(UnicodeRanges.All)
    };
    private AgentSession? _owner;
    private AgentApproval? _approval;
    private AgentTool? _lastTool;

    public AgentToolCard()
    {
        InitializeComponent();
        Disclosure.Click += (_, _) => Expand(!Details.IsVisible);
        Approve.Click += (_, _) => Submit(AgentChoice.Approve);
        Deny.Click += (_, _) => Submit(AgentChoice.Deny);
        Cancel.Click += (_, _) => Submit(AgentChoice.Cancel);
    }

    protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
    {
        _owner = null;
        base.OnDetachedFromVisualTree(e);
    }

    private void Submit(AgentChoice choice)
    {
        if (_approval is { } current && _owner?.Decide(current.Id, choice) == true)
            Disclosure.Focus();
    }

    private void Expand(bool open)
    {
        Details.IsVisible = open;
        Disclosure.Content = open ? "收起详情" : "展开详情";
        AutomationProperties.SetName(Disclosure, $"{Disclosure.Content} · {NameLabel.Text}");
    }

    internal void Display(AgentSession session, AgentTool tool)
    {
        _owner = session;
        var pending = session.Pending?.ToolCallId == tool.Id ? session.Pending : null;
        if (_lastTool != tool)
        {
            NameLabel.Text = tool.Name;
            CallId.Text = tool.Id;
            Arguments.Text = tool.ArgumentsComplete ? Format(tool.Arguments) : tool.Arguments;
            Output.Text = tool.Result;
            ResultPanel.IsVisible = tool.Result != null;
            if (_lastTool == null) Expand(false);
        }
        if (_approval != pending && pending != null) Expand(true);
        _approval = pending;
        _lastTool = tool;
        Review.IsVisible = pending != null || tool.Decision != null;
        Actions.IsVisible = pending != null;
        Prompt.Text = tool.Decision?.Choice switch
        {
            AgentChoice.Approve => "已允许本次调用",
            AgentChoice.Deny => "已拒绝本次调用",
            AgentChoice.Cancel => "已取消确认",
            _ => string.IsNullOrWhiteSpace(pending?.Message) ? "允许本次工具调用？" : pending.Message
        };
        ToolStatus.Text = tool.Result != null ? "已收到结果"
            : session.Phase == AgentPhase.Failed ? "未收到结果"
            : !tool.ArgumentsComplete ? "接收参数"
            : pending != null ? "待确认"
            : "等待结果";
    }

    private static string Format(string text)
    {
        // The headless reducer validates the complete object before it reaches this path.
        using var document = JsonDocument.Parse(text);
        var buffer = new ArrayBufferWriter<byte>();
        using (var writer = new Utf8JsonWriter(buffer, WriterOptions))
            document.RootElement.WriteTo(writer);
        return Encoding.UTF8.GetString(buffer.WrittenSpan);
    }
}
