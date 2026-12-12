# 技能、服务与一次调用

展厅的「工具管理」使用内存清单和本地计算，输入任意服务地址也不会发起网络请求。[示例源码](../samples/Gallery/Catalog.Tools.cs)和[组件测试](../tests/AxisKit.Tests/Agents/Tools/ToolManagementTests.cs)均只包含合成数据。

## SkillBrowser

在左侧按名称、描述或依赖筛选，右侧查看版本、依赖与说明。切换状态时不会读写宿主文件。先安装并启用依赖，再启用使用它的技能。逆序停用或卸载；有依赖者时界面会说明阻塞原因。宿主可监听 `SkillRegistry.Changed` 并在授权范围内持久化状态。

```csharp
var registry = new SkillRegistry();
registry.Add(SkillManifest.Parse(markdown));
var browser = new SkillBrowser { Registry = registry };
```

`SkillManifest.Parse` 读取[Agent Skills](https://agentskills.io/specification)常用的 SKILL.md 前置元数据子集，支持 name、description、简单引号、缩进块和 metadata.version。metadata.dependencies 是本库的可选扩展，使用逗号分隔的标识或单行数组。复杂 YAML 由宿主解析后调用 SkillManifest 构造函数。安装表示将目录条目注册到当前会话。组件不下载包、不执行指令、不解析脚本权限。

应用可选用 `AxisKit.Hosting.Skills.SkillDirectory.Load(trustedRoot)` 读取宿主管理且内容稳定的本地目录，获得上例的 registry。只读取直接子目录中的 UTF-8 SKILL.md，跳过链接和没有清单的目录。最多检查 256 个目录，每份清单不超过 256 KiB。目录名与技能名必须一致。无效文件会使本次加载失败，避免把部分目录误当成完整结果。所有加载项均需显式安装并启用。不要将可被其他用户并发替换的目录作为信任边界。

## McpServerList

`Servers` 接收 McpRegistry，`ProbeAsync` 由宿主注入，成功返回工具数量，失败返回负值。界面保留检测状态、耗时和失败提示。15 秒超时或卸载会请求取消。更新配置时旧探测结果作废。添加、编辑、移除需要 FeedbackHost。HTTP 目标拒绝内嵌凭据、查询参数和片段，仅接受 HTTPS 或本机 HTTP。stdio 只提供本地别名，宿主按受信名单映射可执行文件。禁止直接执行输入文本。

## ToolInspector 与 PermissionDialog

1. 宿主根据已验证来源创建 `ToolDefinition`，在本地判定风险等级。输入定义和参数均限制为 65,536 个 UTF-16 码元和 16 层 JSON。
2. `ToolRequest` 只接受对象根节点并检查 type、properties、required、additionalProperties 布尔值、items、标量 enum、长度、元素数量与最小最大数值。未知约束拒绝调用。该子集不替代服务端 Schema 校验，数字约束采用 .NET decimal 精度。
3. 调用 `PermissionDialog.ShowAsync(host, request, policy)` 进行确认。关闭和取消默认拒绝。写入仅允许一次，高风险还需勾选范围核对。仅只读可选择会话授权，并要求来源、工具名、Schema、风险和原始参数完全一致。点击「撤销会话授权」或卸载检查器即清除。
4. `InvokeAsync` 接收不可变快照和取消令牌。宿主必须重新核验当前主体、来源、参数和目标权限，再转交[可选的 MCP 客户端](mcp-client.md)。取消本地等待不保证远端任务结束。宿主应只返回脱敏后的展示文本，不把凭据放进参数。

```csharp
var inspector = new ToolInspector
{
    Tool = new ToolDefinition("studio", "measure", schema, ToolRisk.ReadOnly),
    Host = feedback,
    ArgumentsJson = json,
    InvokeAsync = invoke
};
```

同一检查器只服务于单一用户和权限范围。更换用户或宿主时销毁旧检查器。独立使用 PermissionPolicy 时，在退出、权限变更和会话切换时调用 RevokeAll。
