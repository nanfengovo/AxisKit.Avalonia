using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using AxisKit.Avalonia.Agents;
using AxisKit.Avalonia.Controls;
using AxisKit.Core.Agents;

namespace Gallery;

public partial class CatalogView
{
    private Control AgentDemo()
    {
        var activity = new AgentActivityView { Title = "生成项目清单预览" };
        var surface = new A2UiSurface();
        surface.Apply("""
            {"version":"1.0","createSurface":{"surfaceId":"preview",
             "catalogId":"https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json",
             "components":[{"id":"root","component":"Text","variant":"caption","text":{"@path":"/summary"}}]}}
            """);
        var summary = new A2UiView { Surface = surface };

        var response = new SelectableTextBlock
        {
            TextWrapping = TextWrapping.Wrap,
            FontFamily = "Menlo, Consolas, monospace",
            FontSize = 12, LineHeight = 19
        };
        var responseBox = new Border { Padding = new Thickness(12), CornerRadius = new CornerRadius(6), Child = response };
        responseBox.Bind(Border.BackgroundProperty, responseBox.GetResourceObservable("AxisSubtle"));
        var result = Action("接收模拟结果", icon: Glyph.Download);
        var fail = Action("模拟服务失败");
        result.Click += (_, _) => Finish(false);
        fail.Click += (_, _) => Finish(true);
        var replay = Action("重新演示", Start, icon: Glyph.Refresh);
        var controls = new WrapPanel();
        foreach (var button in new[] { result, fail, replay })
        {
            button.Size = ControlSize.Small;
            button.Margin = new Thickness(0, 2, 8, 2);
            controls.Children.Add(button);
        }

        void Describe(string value) => surface.Apply(new JsonObject
        {
            ["version"] = "1.0", ["updateDataModel"] = new JsonObject
            {
                ["surfaceId"] = "preview", ["path"] = "/summary", ["value"] = value
            }
        }.ToJsonString());

        void Start()
        {
            result.IsVisible = fail.IsVisible = responseBox.IsVisible = false;
            var session = new AgentSession();
            session.Apply("""{"type":"RUN_STARTED","threadId":"preview","runId":"draft"}""");
            session.Apply("""{"type":"STEP_STARTED","stepName":"检查项目名称和状态字段"}""");
            session.Apply("""{"type":"STEP_FINISHED","stepName":"检查项目名称和状态字段"}""");
            session.Apply("""{"type":"TOOL_CALL_START","toolCallId":"call_01","toolCallName":"preview_table"}""");
            session.Apply("""{"type":"TOOL_CALL_ARGS","toolCallId":"call_01","delta":"{\"source\":\"projects\","}""");
            session.Apply("""{"type":"TOOL_CALL_ARGS","toolCallId":"call_01","delta":"\"limit\":2,\"format\":\"csv\"}"}""");
            session.Apply("""{"type":"TOOL_CALL_END","toolCallId":"call_01"}""");
            session.Apply("""
                {"type":"RUN_FINISHED","threadId":"preview","runId":"draft",
                 "outcome":{"type":"interrupt","interrupts":[{"id":"review_01","reason":"tool_call",
                 "toolCallId":"call_01","message":"允许读取两条示例记录并生成 CSV 预览？"}]}}
                """);
            session.DecisionMade += (_, decision) =>
            {
                response.Text = "resume  " + decision.ToResumeJson();
                responseBox.IsVisible = result.IsVisible = fail.IsVisible = true;
                Describe("本地已记录选择。可继续接收模拟结果，或观察服务失败时的状态。");
            };
            activity.Session = session;
            Describe("本机演示使用合成记录。不会访问外部服务或写入文件。");
        }

        void Finish(bool error)
        {
            if (activity.Session is not { Phase: AgentPhase.Responded } session) return;
            result.IsVisible = fail.IsVisible = false;
            session.Apply("""{"type":"RUN_STARTED","threadId":"preview","runId":"response"}""");
            if (error)
            {
                session.Apply("""{"type":"RUN_ERROR","message":"模拟服务不可用，未收到本次工具调用结果。"}""");
                Describe("保留用户选择和调用参数，方便排查。");
                return;
            }

            var content = session.Tools[0].Decision!.Choice switch
            {
                AgentChoice.Approve => "项目,状态\n图标规范,已发布\n表单组件,草稿",
                AgentChoice.Deny => "服务已确认拒绝，未读取记录。",
                _ => "服务已确认取消，未生成预览。"
            };
            session.Apply(new JsonObject
            {
                ["type"] = "TOOL_CALL_RESULT", ["messageId"] = "response_01", ["toolCallId"] = "call_01", ["content"] = content
            }.ToJsonString());
            session.Apply("""{"type":"RUN_FINISHED","threadId":"preview","runId":"response"}""");
            Describe("已收到模拟服务返回，可在工具详情中查看内容。");
        }

        Start();
        return Stack(false, activity, summary, responseBox, controls);
    }
}
