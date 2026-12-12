using System.Runtime.CompilerServices;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using AxisKit.Avalonia.Agents;
using AxisKit.Core.Agents;
using AxisKit.Core.Agents.Hosting;
using AxisKit.Core.Agents.Spatial;
using AxisKit.Core.Scene;

namespace Gallery;

public partial class CatalogView
{
    private void SpatialAgents()
    {
        var scene = SceneSamples.Workshop(.38);
        var spatial = new SpatialContext(scene);
        var unit = scene.Vehicles[0].Target;
        var exit = scene.Markers[^1].Target;
        var route = scene.Paths[^1].Target!;
        spatial.SetDetails(unit, [new("采样间隔", "2 秒"), new("轨迹", "主通道"), new("来源", "本地样例")],
            [new("目标", exit), new("当前路线", route)]);
        spatial.SetDetails(exit, [new("区域", "东侧"), new("类型", "终点")], [new("关联对象", unit)]);
        spatial.SetDetails(route, [new("沿途点", "6"), new("耗时", "42 秒")], [new("起点", scene.Markers[0].Target), new("终点", exit)]);
        spatial.Annotate(unit, "复核转向位置");
        spatial.Annotate(exit, "检查终点通行状态");
        spatial.Select(unit);
        var annotations = new SceneAnnotation { Context = spatial, MentionOnPick = true };
        var time = new Slider { Minimum = 0, Maximum = 1, Value = .38 };
        global::Avalonia.Automation.AutomationProperties.SetName(time, "移动场景对象");
        time.ValueChanged += (_, _) => spatial.Update(SceneSamples.Workshop(time.Value));
        var scrub = new Grid { ColumnDefinitions = new("Auto,*"), ColumnSpacing = 12 };
        var caption = Muted("移动对象");
        caption.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn(time, 1);
        scrub.Children.AddRange([caption, time]);
        var left = new Grid { RowDefinitions = new("*,Auto"), RowSpacing = 8, Height = 498 };
        Grid.SetRow(scrub, 1);
        left.Children.AddRange([annotations, scrub]);

        var session = new AgentConversation("spatial-demo", new AgentCatalog([]), new SpatialHost(spatial));
        var conversation = new SpatialConversation { Height = 498, Context = spatial, Conversation = session };
        conversation.Chat.Composer.Commands = ["空间坐标", "核对批注"];
        conversation.Chat.Prompts.Items = [new("空间坐标", "这个对象的坐标在哪？"), new("核对批注", "有哪些批注需要核对？")];
        _ = session.SendAsync(new AgentPrompt("这台车还有哪些批注需要核对？",
            [spatial.Entities.First(e => e.Id == SpatialContext.Key(unit))]));

        var workspace = new Grid { ColumnSpacing = 20, RowSpacing = 14 };
        void Arrange(bool narrow)
        {
            workspace.ColumnDefinitions = new ColumnDefinitions(narrow ? "*" : "1.2*,*");
            workspace.RowDefinitions = new RowDefinitions(narrow ? "Auto,Auto" : "Auto");
            Grid.SetRow(conversation, narrow ? 1 : 0);
            Grid.SetColumn(conversation, narrow ? 0 : 1);
        }
        Arrange(false);
        workspace.Children.AddRange([left, conversation]);
        workspace.SizeChanged += (_, args) =>
        {
            var narrow = args.NewSize.Width < 790;
            if (narrow != (workspace.ColumnDefinitions.Count == 1)) Arrange(narrow);
        };
        workspace.DetachedFromVisualTree += (_, _) => session.Stop();
        Example("场景批注与对话", workspace, """
            var context = new SpatialContext(frame);
            var notes = new SceneAnnotation { Context = context, MentionOnPick = true };
            var chat = new SpatialConversation { Context = context, Conversation = session };
            context.Annotate(target, "检查终点通行状态");
            """);
        Example("实体属性与关联对象", new EntityInspector { Context = spatial }, """
            context.SetDetails(vehicle, [new("采样间隔", "2 秒")], [new("目标", exit)]);
            context.Select(vehicle);
            var inspector = new EntityInspector { Context = context };
            """);
        var baseline = new ScenarioTrack("主通道", TimeSpan.FromSeconds(42), t => SceneSamples.Workshop(t.TotalSeconds / 42));
        var alternate = new ScenarioTrack("中线直行", TimeSpan.FromSeconds(27), Alternative);
        var comparison = new ScenarioComparison(baseline, alternate);
        comparison.Seek(TimeSpan.FromSeconds(19));
        Example("方案对比与同步回放", new ScenarioCompare { Model = comparison, Height = 376 }, """
            var model = new ScenarioComparison(baseline, candidate);
            var compare = new ScenarioCompare { Model = model };
            model.Seek(TimeSpan.FromSeconds(19));
            model.Play();
            """);
    }

    private static SceneFrame Alternative(TimeSpan elapsed)
    {
        var frame = SceneSamples.Workshop(0);
        var distance = elapsed.TotalSeconds * 20 / 27;
        var point = distance <= 7 ? new ScenePoint(distance - 7, -3) :
            distance <= 13 ? new ScenePoint(0, distance - 10) : new ScenePoint(distance - 13, 3);
        var heading = distance is > 7 and <= 13 ? Math.PI / 2 : 0;
        var path = new ScenePath([new(-7, -3), new(0, -3), new(0, 3), new(7, 3)], true) { Id = "route" };
        return frame with
        {
            Paths = [.. frame.Paths.Where(p => !p.Highlighted), path],
            Vehicles = [frame.Vehicles[0] with { Position = point, Heading = heading }]
        };
    }

    private sealed class SpatialHost(SpatialContext context) : IAgentHost
    {
        public async IAsyncEnumerable<string> StreamAsync(AgentRequest request,
            [EnumeratorCancellation] CancellationToken cancellationToken)
        {
            // Snapshot facts before yielding. A later pick or scrub must not retarget this answer.
            var references = request.Prompt.Entities.Select(x => x.Id).ToHashSet(StringComparer.Ordinal);
            var facts = new List<string>();
            foreach (var target in context.Frame.GetTargets().Where(t => references.Contains(SpatialContext.Key(t))))
            {
                var anchor = context.Frame.Resolve(target)!;
                var pending = context.Notes.Where(n => n.Target == target && !n.Resolved).Select(n => n.Text).ToList();
                var result = request.Prompt.Text.Contains("坐标")
                    ? $"坐标为 ({anchor.Position.X:0.##}, {anchor.Position.Y:0.##}, {anchor.Position.Z:0.##})。"
                    : pending.Count > 0 ? $"有 {pending.Count} 条待核对批注。{string.Join("、", pending)}。" : "没有待核对的批注。";
                facts.Add($"{anchor.Label} · {anchor.Status}\n{result}");
            }
            if (facts.Count == 0) facts.Add("请在视口点选对象，确认输入框中出现对象引用后再提问。");
            var identity = $"\"threadId\":\"{request.ThreadId}\",\"runId\":\"{request.RunId}\"";
            yield return $"{{\"type\":\"RUN_STARTED\",{identity}}}";
            yield return """{"type":"TEXT_MESSAGE_START","messageId":"reply","role":"assistant"}""";
            foreach (var fact in facts)
            {
                if (request.History.Count > 0) await Task.Delay(250, cancellationToken);
                var delta = JsonEncodedText.Encode(fact + "\n");
                yield return $"{{\"type\":\"TEXT_MESSAGE_CONTENT\",\"messageId\":\"reply\",\"delta\":\"{delta}\"}}";
            }
            yield return """{"type":"TEXT_MESSAGE_END","messageId":"reply"}""";
            yield return $"{{\"type\":\"RUN_FINISHED\",{identity}}}";
        }
    }
}
