using System.Runtime.CompilerServices;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using AxisKit.Avalonia.Agents;
using AxisKit.Avalonia.Controls;
using AxisKit.Core;
using AxisKit.Core.Agents;
using AxisKit.Core.Agents.Hosting;

namespace Gallery;

public partial class CatalogView
{
    private void Chat()
    {
        var catalog = new AgentCatalog([
            new(AgentCapabilityKind.Skill, "studio", "compare-routes", "路线对比", "按耗时和检查点整理差异，保留原始路线。"),
            .. AgentDiscovery.FromMcpResult("atlas", AgentCapabilityKind.McpResource,
                """{"resources":[{"uri":"sample://scene","name":"场景快照","description":"读取合成场景内的对象位置。"}]}"""),
            .. AgentDiscovery.FromMcpResult("atlas", AgentCapabilityKind.McpTool,
                """{"tools":[{"name":"estimate","title":"估算耗时","description":"根据样例距离和速度计算，不发出控制指令。","inputSchema":{"type":"object"}}]}"""),
            .. AgentDiscovery.FromMcpResult("studio", AgentCapabilityKind.McpPrompt,
                """{"prompts":[{"name":"brief","title":"交接模板","description":"将本轮上下文整理为简短的交接说明。"}]}"""),
            .. AgentDiscovery.FromAgentCard("reviewer",
                """{"skills":[{"id":"inspect","name":"空间复核助手","description":"模拟把当前对象交给另一个 Agent 复核。","tags":["spatial"]}]}""")
        ]);
        var picker = new AgentCapabilityPicker { Catalog = catalog, Selection = catalog.Items[0] };
        var chat = new AgentChatView();
        chat.Bind(AgentChatView.CapabilityProperty, picker.GetObservable(AgentCapabilityPicker.SelectionProperty));
        var vehicle = new AgentEntity("V-01", "V-01");
        chat.Composer.Entities = [vehicle, new("V-02", "V-02"), new("B-03", "B-03")];
        chat.Composer.Commands = ["对比路线", "列出检查点", "生成摘要"];
        picker.PropertyChanged += (_, change) =>
        {
            if (change.Property == AgentCapabilityPicker.SelectionProperty) UpdatePrompts();
        };
        UpdatePrompts();
        void UpdatePrompts() => chat.Prompts.Items = picker.Selection?.Kind switch
        {
            AgentCapabilityKind.McpTool => [new("估算耗时", "以 2 m/s 通过 54 m 需要多久？")],
            AgentCapabilityKind.McpResource => [new("读取位置", "显示当前位置和附近的检查点。", vehicle)],
            AgentCapabilityKind.McpPrompt => [new("生成交接说明", "把当前对象整理成交接说明。")],
            AgentCapabilityKind.A2ASkill => [new("请求复核", "请复核建议路线。", vehicle)],
            null => [new("会话概况", "当前会话包含哪些信息？")],
            _ => [new("对比路线", "比较两条路线的预计耗时。", vehicle),
            new("查看检查点", "需要核对哪些检查点？"), new("生成摘要", "生成一份简短的交接摘要。")]
        };

        var host = new SampleConversationHost();
        var start = Action("新对话", null, ButtonKind.Text, Glyph.Plus);
        start.Size = ControlSize.Small;
        var title = Stack(true, new LineIcon { NameKey = Glyph.Spark }, new TextBlock
        {
            Text = "空间助手", FontWeight = global::Avalonia.Media.FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center
        }, Badge("本地演示", Tone.Neutral));
        var header = new Grid { ColumnDefinitions = new("*,Auto") };
        Grid.SetColumn(start, 1);
        header.Children.AddRange([title, start]);
        var main = new Grid { RowDefinitions = new("Auto,*"), RowSpacing = 14 };
        Grid.SetRow(chat, 1);
        main.Children.AddRange([header, chat]);
        var sidebar = new Border { BorderThickness = new Thickness(1, 0, 0, 0), Padding = new Thickness(16, 0, 0, 0), Child = picker };
        sidebar.Bind(Border.BorderBrushProperty, sidebar.GetResourceObservable("AxisStroke"));
        var body = new Grid { ColumnDefinitions = new("*,248"), ColumnSpacing = 18, Height = 524 };
        Grid.SetColumn(sidebar, 1);
        body.Children.AddRange([main, sidebar]);
        AgentConversation NewConversation() => new(Guid.NewGuid().ToString("N"), catalog, host);
        start.Click += (_, _) =>
        {
            chat.Conversation?.Stop();
            chat.Conversation = NewConversation();
        };
        body.DetachedFromVisualTree += (_, _) => chat.Conversation?.Stop();
        chat.Conversation = NewConversation();
        // The initial exchange traverses the same reducer as a user-submitted turn.
        _ = chat.Conversation.SendAsync(new AgentPrompt("这两条路线的耗时差多少？", [vehicle]), picker.Selection);
        Example("多轮对话", body, """
            var session = new AgentConversation(threadId, catalog, host);
            var chat = new AgentChatView { Conversation = session };
            var picker = new AgentCapabilityPicker { Catalog = catalog };
            chat.Bind(AgentChatView.CapabilityProperty,
                picker.GetObservable(AgentCapabilityPicker.SelectionProperty));
            """);
    }

    // Only synthetic events, no executable skills or external transports.
    private sealed class SampleConversationHost : IAgentHost
    {
        private bool _initial = true;

        public async IAsyncEnumerable<string> StreamAsync(AgentRequest request,
            [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            var immediate = _initial;
            _initial = false;
            var step = request.Capability?.Kind switch
            {
                AgentCapabilityKind.Skill => "比较两条样例路线",
                AgentCapabilityKind.McpTool => "计算样例耗时",
                AgentCapabilityKind.McpResource => "读取场景快照",
                AgentCapabilityKind.McpPrompt => "整理交接说明",
                AgentCapabilityKind.A2ASkill => "模拟协作复核",
                _ => "汇总会话"
            };
            var entity = request.Prompt.Entities.FirstOrDefault()?.Label
                ?? request.History.LastOrDefault()?.Prompt.Entities.FirstOrDefault()?.Label ?? "当前场景";
            var answer = request.Capability?.Kind switch
            {
                AgentCapabilityKind.McpResource => $"{entity} 的样例位置是 (12, 8)。附近有两个检查点，分别为 B-02 和 B-03。",
                AgentCapabilityKind.McpTool => "以样例速度 2 m/s 匀速通过 54 m，预计耗时 27 秒。此估算未计入等待时间。",
                AgentCapabilityKind.McpPrompt => $"交接对象　{entity}\n待核对　B-02 与 B-03 的通行状态\n备注　尚未应用建议路线。",
                AgentCapabilityKind.A2ASkill => $"复核助手回复（模拟）\n{entity} 的建议路线经过 B-03。请确认该检查点可通行，再决定是否采用。",
                AgentCapabilityKind.Skill when request.Prompt.Text.Contains("检查点") =>
                    "先检查 B-02，再确认 B-03 是否可通行。任一检查点不可达时，保留原路线。",
                AgentCapabilityKind.Skill when request.Prompt.Text.Contains("摘要") =>
                    $"交接摘要 · {entity} 的备选路线预计节省 15 秒，B-03 仍待核对。原路线未变更。",
                AgentCapabilityKind.Skill => $"{entity} 的建议路线预计节省 15 秒，耗时缩短约 35.7%。\n当前路线 42 秒，建议路线 27 秒。请先核对 B-03 的通行状态，原路线保持不变。",
                _ => $"当前会话已有 {request.History.Count} 轮完整对话。选择右侧能力，可以用 {entity} 体验路线对比、估算或协作复核。"
            };
            var identity = $"\"threadId\":{Quote(request.ThreadId)},\"runId\":{Quote(request.RunId)}";
            yield return $"{{\"type\":\"RUN_STARTED\",{identity}}}";
            yield return $"{{\"type\":\"STEP_STARTED\",\"stepName\":{Quote(step)}}}";
            yield return """{"type":"TEXT_MESSAGE_START","messageId":"reply","role":"assistant"}""";
            for (var i = 0; i < answer.Length; i += 3)
            {
                if (!immediate) await Task.Delay(95, cancellationToken);
                var delta = answer.Substring(i, Math.Min(3, answer.Length - i));
                yield return $"{{\"type\":\"TEXT_MESSAGE_CONTENT\",\"messageId\":\"reply\",\"delta\":{Quote(delta)}}}";
            }
            yield return """{"type":"TEXT_MESSAGE_END","messageId":"reply"}""";
            yield return $"{{\"type\":\"STEP_FINISHED\",\"stepName\":{Quote(step)}}}";
            yield return $"{{\"type\":\"RUN_FINISHED\",{identity}}}";
        }

        private static string Quote(string value) => $"\"{JsonEncodedText.Encode(value)}\"";
    }
}
