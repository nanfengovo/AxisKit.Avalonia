# Agent 工作台 · 22 个可组合控件

[在线展厅](https://nanfengovo.github.io/AxisKit.Avalonia/)按 `/` 搜索下表的页面名称。桌面按 ⌘ K 或 Ctrl K。控件位于 `AxisKit.Avalonia.Agents`，各自的状态模型位于 [AxisKit.Core.Agents](../src/AxisKit.Core/Agents)。按使用场景组合，应用可自行决定是否引入 [AxisKit.Hosting](../src/AxisKit.Hosting)。

## 在展厅逐项检查

| 页面与示例 | 控件或对话框入口 | 可验证的行为 |
| --- | --- | --- |
| [消息与附件](../samples/Gallery/Catalog.Messaging.cs) | ConversationList | 搜索、分组、置顶、重命名，切换会话保留草稿 |
| 消息与附件 | MarkdownMessage | 原生显示标题、段落、引用、列表、表格及基础数学符号 |
| 消息与附件 | CodeBlock | 代码着色、折叠、复制原文 |
| 消息与附件 | AttachmentPicker | 选择、拖放、预览 PNG，模拟上传、取消和重试 |
| 消息与附件 | MessageActions | 引用、编辑、重新生成、分支和可撤销的反馈 |
| [工具管理](../samples/Gallery/Catalog.Tools.cs) | SkillBrowser | 查看技能版本、依赖和说明，按依赖顺序启停 |
| 工具管理 | McpServerList | 编辑服务，显示连接探测结果和耗时 |
| 工具管理 | ToolInspector | 查看输入约束、校验 JSON、调用或停止等待、查看结果 |
| 工具管理 | PermissionDialog | 复核来源、风险与参数。写操作限本次，只读授权可撤销 |
| [多助手协作](../samples/Gallery/Catalog.Team.cs) | AgentSelector | 按技能、名称和可用状态过滤 |
| 多助手协作 | AgentCard | 预览能力，向指定助手提出委派请求 |
| 多助手协作 | DelegationTimeline | 选择父子任务，补充输入、请求取消，等待回执 |
| 多助手协作 | ArtifactViewer | 切换文本版本、逐行对比、复制与导出 |
| [空间协作](../samples/Gallery/Catalog.SpatialAgents.cs) | SpatialConversation | 选取实体，携带结构化引用提问 |
| 空间协作 | SceneAnnotation | 批注跟随实体移动，可编辑、解决或移除 |
| 空间协作 | EntityInspector | 查看坐标、属性和待办，跳转到关联对象 |
| 空间协作 | ScenarioCompare | 并排同步镜头，拖动时间轴、切换倍速、核对耗时差 |
| [运行检查](../samples/Gallery/Catalog.Diagnostics.cs) | RunInspector | 检索事件与报文，只看错误，选择事件定位时间轴 |
| 运行检查 | TokenUsage | 查看输入、输出、缓存、上下文占比和按费率估算的费用 |
| 运行检查 | ContextViewer | 搜索上下文树，查看分项用量和允许展示的内容 |
| 运行检查 | EventReplay | 实时跟随、暂停、单步、拖动和倍速回放 |
| [提示词编辑](../samples/Gallery/Catalog.Diagnostics.cs) | PromptEditor | 填变量、预览、保存与恢复模板，试运行交给本地回显 |

展厅中的服务探测、上传、助手回答与任务回执均为本地演示。浏览器不引用 Hosting，也不读取本机技能目录。更多说明见[消息与附件](messaging.md)、[技能与权限](agent-tools.md)、[三维联动](spatial-agents.md)和[AG-UI / A2UI](agents.md)。

## 委派与产出物

```csharp
using AxisKit.Avalonia.Agents;
using AxisKit.Core.Agents.Collaboration;

var profile = AgentProfile.FromCard(sourceId, cardJson, AgentAvailability.Available);
var picker = new AgentSelector { Agents = new[] { profile }, SelectedAgent = profile };
var card = new AgentCard { Profile = profile };
var log = new DelegationLog();
var timeline = new DelegationTimeline { Log = log };
var viewer = new ArtifactViewer { ComparePrevious = true };
```

将选择器的 SelectedAgent 绑定到卡片的 Profile。宿主收到 DelegationRequested 后，先检查接收方和可发送内容。将服务返回的任务用 `log.Apply(task)` 写入，父任务先于子任务。InputRequested 和 CancelRequested 都只传达意图。按选中任务设置 `viewer.History`，无产出物时清空。文本导出可通过 SaveAsync 交给应用控制。跨服务场景需映射全局唯一的任务标识。

## 回放与调试

```csharp
using AxisKit.Avalonia.Agents;
using AxisKit.Core.Agents.Diagnostics;

var recording = new RunRecording("demo", "run-01");
recording.Capture(TimeSpan.Zero,
    """{"type":"RUN_STARTED","threadId":"demo","runId":"run-01"}""", "开始核对");
var inspector = new RunInspector { Recording = recording };
var replay = new EventReplay { Recording = recording };
var root = new ContextNode("本轮", "", 0, false,
    new("问题", "比较两个方案", 16), new("保留项", "", 8, true));
var tree = new ContextViewer { Root = root };
var usage = new TokenUsage { Report = new TokenReport(root.Tokens, 10, 0, 34, 8192) };
var prompt = new PromptWorkspace { Template = "比较 {{对象}} 的方案" };
prompt.Values["对象"] = "V-01";
prompt.Save();
var editor = new PromptEditor { Workspace = prompt };
```

- 宿主只提交允许显示和保留的数据，先移除密钥和敏感字段。用同一个 Recording 联动列表与播放条。默认保留最近 2048 帧，按单调时间写入。回放只移动读指针，不触发远端调用。挂载控件后在 UI 线程更新模型。
- Token 数与单价由宿主提供。缓存属于输入的一部分。上下文树的父节点自动累加子项，传入当前节点自身的占用即可。隐藏节点不保存正文和子树，名称仍会显示。
- 模板只对双花括号中的标识执行一次替换。版本记录模板，不保存变量值。试运行通过 TestRequested 返回预览文本，由应用选择是否发给模型。

## 可选宿主适配器

| 接入 | 能力及范围 |
| --- | --- |
| [文本模型与本地会话](chat-host.md) | Chat Completions 单路文本 SSE，可信目录中的明文 JSON 快照。带工具或实体的请求需另配宿主 |
| [本地 Skills](agent-tools.md) | 从受信目录读取 SKILL.md 子集，加载后默认未安装、未启用，不运行脚本 |
| [MCP](mcp-client.md) | stdio、Streamable HTTP 的 POST，工具、资源与提示模板。无 OAuth 或双向采样 |
| [A2A](a2a-client.md) | HTTP+JSON 文本任务，发现、委派、继续、查询和取消。无二进制或订阅 |

服务凭据、允许的目标、用户授权、文件存储与保留策略由应用管理。连接成功、获准调用、服务接受和执行完成需要分别呈现。
