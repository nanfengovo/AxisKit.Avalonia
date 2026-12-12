using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using AxisKit.Avalonia.Agents;
using AxisKit.Core;
using AxisKit.Core.Agents.Diagnostics;

namespace Gallery;

public partial class CatalogView
{
    private void Diagnostics()
    {
        var run = new RunRecording("workspace", "run-042");
        run.Capture(TimeSpan.Zero, """{"type":"RUN_STARTED","threadId":"workspace","runId":"run-042"}""", "开始路线复核");
        run.Capture(TimeSpan.FromMilliseconds(520), """{"type":"STEP_STARTED","stepName":"读取场景快照"}""", "读取场景快照");
        run.Record(new(TimeSpan.FromSeconds(1.4), "RESOURCE_ERROR", "快照已过期", "样例版本 18 已过期，正在读取最新版本。", Tone.Error));
        run.Capture(TimeSpan.FromSeconds(2.1), """{"type":"STEP_FINISHED","stepName":"读取场景快照"}""", "更新至版本 19", Tone.Success);
        run.Capture(TimeSpan.FromSeconds(3.6), """{"type":"TEXT_MESSAGE_START","role":"assistant","messageId":"reply"}""", "生成摘要");
        run.Capture(TimeSpan.FromSeconds(4.2), """{"type":"TEXT_MESSAGE_CONTENT","messageId":"reply","delta":"建议路线预计节省 15 秒。"}""", "建议路线预计节省 15 秒");
        run.Capture(TimeSpan.FromSeconds(5.3), """{"type":"TEXT_MESSAGE_END","messageId":"reply"}""", "回复结束");
        run.Capture(TimeSpan.FromSeconds(6.1), """{"type":"RUN_FINISHED","threadId":"workspace","runId":"run-042"}""", "复核结束", Tone.Success);
        run.Seek(2);
        Example("事件回放", Stack(false, new EventReplay { Recording = run }, new RunInspector { Recording = run }), """
            var run = new RunRecording(threadId, runId);
            run.Capture(elapsed, displaySafeJson, summary);
            var replay = new EventReplay { Recording = run };
            var inspector = new RunInspector { Recording = run };
            """);
        var root = new ContextNode("本次请求", "选中目录中的节点，查看实际提交的上下文及每项占用。", 0, false,
            new("任务说明", "对比当前路线和建议路线的检查点，列出耗时差异。", 416),
            new("会话历史", "已完成的 3 轮对话", 0, false,
                new("前两轮摘要", "引用 B-02 入口的检查记录。", 760),
                new("上一轮复核", "检查点 B-03 仍待确认。", 504)),
            new("工具结果", "场景 19 · 当前路线 42 秒，建议路线 27 秒。", 1280),
            new("运行环境", "", 112, true));
        Example("用量与上下文", Stack(false,
            new TokenUsage { Report = new TokenReport(root.Tokens, 384, 1280, root.Tokens + 384, 8192, new(2, .5m, 8, "USD · 示例费率")) },
            new ContextViewer { Root = root }), """
            var usage = new TokenUsage { Report = report };
            var tree = new ContextViewer { Root = context };
            """);
    }

    private void Prompts()
    {
        var model = new PromptWorkspace { Template = "请核对 {{对象}} 的预计耗时。" };
        model.Save();
        model.Template = "请核对 {{对象}} 的两条路线。\n当前耗时 {{当前}} 秒，建议耗时 {{建议}} 秒。\n请给出耗时差异和需要人工确认的事项。";
        model.Values["对象"] = "V-01";
        model.Values["当前"] = "42";
        model.Values["建议"] = "27";
        model.Save();
        var editor = new PromptEditor { Workspace = model };
        var output = new SelectableTextBlock { Text = "点击试运行，可查看本地模拟宿主收到的完整文本。", TextWrapping = TextWrapping.Wrap, LineHeight = 23 };
        editor.TestRequested += (_, text) => output.Text = $"收到 {text.Length} 字符 · 本地回显\n\n{text}";
        Example("模板与变量", editor, """
            var editor = new PromptEditor { Workspace = workspace };
            editor.TestRequested += (_, rendered) => Preview(rendered);
            """);
        Example("试运行 · 本地回显", output, """
            var preview = workspace.Render();
            if (preview.Unresolved.Length == 0) Preview(preview.Text);
            """);
    }
}
