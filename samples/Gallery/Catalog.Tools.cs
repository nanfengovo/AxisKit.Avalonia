using System.Globalization;
using System.Text.Json;
using AxisKit.Avalonia.Agents;
using AxisKit.Core.Agents;
using AxisKit.Core.Agents.Tools;

namespace Gallery;

public partial class CatalogView
{
    private void AgentTools()
    {
        var skills = new SkillRegistry();
        skills.Add(SkillManifest.Parse("""
            ---
            name: route-compare
            description: 对比两条候选路线的里程、耗时和检查点，生成交接摘要。
            metadata:
              version: "1.4.0"
              dependencies: scene-reader
            ---
            读取场景快照，按相同起点和终点匹配记录。
            列出耗时差异及需要人工核对的检查点。
            """));
        skills.Add(new("scene-reader", "从样例场景中读取空间对象及其位置。", "2.1.0", [],
            "仅获取所选对象的位置快照。"));
        skills.Add(new("brief-writer", "根据本轮的采样数据整理交接摘要。", "1.0.0", ["scene-reader"],
            "按时间排序，保留对象标识和估算依据。"));
        skills.Install("scene-reader");
        skills.SetEnabled("scene-reader", true);
        skills.Install("route-compare");
        skills.SetEnabled("route-compare", true);
        Example("技能目录", new SkillBrowser { Registry = skills }, """
            var catalog = new SkillRegistry();
            catalog.Add(SkillManifest.Parse(markdown));
            var browser = new SkillBrowser { Registry = catalog };
            """);

        var registry = new McpRegistry();
        registry.Save(new("Atlas", McpTransport.StreamableHttp, "https://atlas.example.invalid/mcp"));
        registry.Save(new("Studio", McpTransport.Stdio, "studio-local"));
        _ = registry.ProbeAsync("Atlas", (_, _) => Task.FromResult(3));
        Example("MCP 服务 · 本地模拟", new McpServerList
        {
            Servers = registry, Host = Feedback,
            ProbeAsync = async (server, token) =>
            {
                await Task.Delay(400, token);
                return server.Name switch { "Atlas" => 3, "Studio" => 2, _ => -1 };
            }
        }, """
            var servers = new McpRegistry();
            servers.Save(new McpServer("Studio", McpTransport.Stdio, "studio-local"));
            var list = new McpServerList { Servers = servers, Host = feedback, ProbeAsync = probe };
            """);

        const string schema = """
            {
              "type": "object",
              "properties": {
                "distance": { "type": "number", "minimum": 1, "maximum": 5000 },
                "speed": { "type": "number", "minimum": 0.1, "maximum": 10 }
              },
              "required": ["distance", "speed"],
              "additionalProperties": false
            }
            """;
        var definition = new ToolDefinition("Atlas", "estimate_time", schema, ToolRisk.ReadOnly);
        var inspector = new ToolInspector
        {
            Tool = definition, Host = Feedback,
            ArgumentsJson = "{\n  \"distance\": 54,\n  \"speed\": 2\n}",
            InvokeAsync = async (request, token) =>
            {
                if (request.Tool != definition) throw new InvalidOperationException();
                using var doc = JsonDocument.Parse(request.ArgumentsJson);
                var seconds = doc.RootElement.GetProperty("distance").GetDecimal() / doc.RootElement.GetProperty("speed").GetDecimal();
                await Task.Delay(380, token);
                return string.Create(CultureInfo.InvariantCulture, $"预计耗时  {seconds:0.##} s   ·   未计入等待时间");
            }
        };
        Example("工具调试与权限核对", inspector, """
            var inspector = new ToolInspector
            {
                Tool = new ToolDefinition(source, name, schema, ToolRisk.ReadOnly),
                Host = feedback, ArgumentsJson = json, InvokeAsync = invoke
            };
            """);
    }
}
