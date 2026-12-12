# Agent 对话与能力接入设计

用户在同一个工作区里选中对象、提出问题、核对依据，再决定是否允许操作。**对话保留上下文，执行权留给宿主。** 例如选中 `V-01` 后问「刚才为什么等待」，输入区应能让人看清本次引用了哪台设备、准备把哪些资料发给谁。用户只想查记录时，无需先配置一组协议。

这里比较了有公开文档或源码的代表性实现，重点看 Vue、桌面控件、对话运行时和开源客户端。下文的交互建议供设计与接入评审使用，实际支持范围见[对话接口](../src/AxisKit.Core/Agents/Hosting/)和[协议子集](agents.md)。未对每个产品进行实机测试。

## 延续已有的工作方式

沿用现有管理前端的常驻页签、紧凑筛选、列表与详情抽屉，布局与主题对照 [SoybeanAdmin 的 Naive UI 版本](https://naive.soybeanjs.cn/home)及其[源码](https://github.com/soybeanjs/soybean-admin)。页面尺寸、颜色和密度遵循[桌面设计规范](design.md)。

- **工作区**保留当前表格或三维视口，旁边显示会话。窄窗口可将会话收进抽屉。返回原页面时保留筛选、镜头和草稿。
- **输入区**将本轮引用的对象和能力与正文分开。常用入口放在输入框旁，完整目录提供搜索、来源和可用状态。点击建议先填入草稿，执行前仍可检查和修改。
- **消息区**以答复为主。把耗时、公开步骤和引用放在对应答复下方。只读查询可折叠成摘要，写操作保留对象、参数差异和决定。错误直接显示在所属轮次，重试前允许修改输入。
- **详情区**复用已有的日志与空间选择交互。证据链接定位原始记录，地图引用定位对象。定位、添加到对话和授予执行权是三个独立动作。

## 值得借鉴的交互

| 参考实现 | 可核对的做法 | 桌面设计取舍 |
| --- | --- | --- |
| [ChatGPT Web 的 Vue 页面源码](https://github.com/Chanzhaoyu/chatgpt-web/blob/main/src/views/chat/index.vue) | 组合 Naive UI 输入、自动补全、请求取消和按滚动位置跟随 | 沿用原生编辑器及输入法。候选列表展开时，回车优先选词，避免误发 |
| [Element Plus X BubbleList](https://element-plus-x.com/en/components/bubbleList/) 与 [Nuxt UI ChatMessages](https://ui.nuxt.com/docs/components/chat-messages) | 区分自动跟随与回到最新消息 | 翻阅旧证据时冻结阅读位置。新片段抵达只更新提示，点击「回到最新」恢复跟随 |
| [TDesign Vue Next](https://github.com/Tencent/tdesign-vue-next) 与 [CopilotKit](https://docs.copilotkit.ai/) | 前者独立提供对话组件包，后者提供对话、生成界面与人工介入能力 | 保留可单独嵌入的输入框、消息、审批和卡片，普通表单无需配置 Agent 服务 |
| [Telerik WPF RadChat](https://www.telerik.com/products/wpf/documentation/controls/radchat/features/suggested-actions) | 将建议动作与对话放在一起 | 根据当前对象提供两三个具体追问。对象切换后更新候选，保留已经编辑的内容 |
| [AI SDK UI](https://ai-sdk.dev/docs/ai-sdk-ui/chatbot) 与 [.NET IChatClient](https://learn.microsoft.com/en-us/dotnet/ai/ichatclient) | 前者分开管理输入、消息、请求状态和错误，后者提供可替换的对话服务接口 | 发送后锁定本轮输入快照，等待首个片段时即可停止。模型适配留在宿主 |
| [AI Elements Tool](https://elements.ai-sdk.dev/components/tool)、[Confirmation](https://elements.ai-sdk.dev/components/confirmation) 与 [assistant-ui](https://www.assistant-ui.com/docs/tools/tool-approvals) | 参数生成、批准请求、用户决定和工具输出分别呈现 | 参数未齐时禁用批准。批准后显示「等待结果」，即使服务随后失败也保留原决定 |
| [Cherry Studio](https://github.com/CherryHQ/cherry-studio)、[LibreChat MCP](https://www.librechat.ai/docs/features/mcp) 和 [Skills](https://www.librechat.ai/docs/features/skills) | 客户端可组合技能和 MCP。LibreChat 在输入区标识已选服务，并区分断开与需认证 | 显示本轮来源。服务离线或需登录时提供具体原因。连接配置和密钥管理留在宿主设置中 |

## 五种接入各自解决什么问题

| 能力与官方依据 | 给用户看的内容 | 宿主适配责任 |
| --- | --- | --- |
| [Agent Skills](https://agentskills.io/specification) | 技能名称、用途、来源，例如「对比两次采样」。先展示摘要，按需查看说明 | 从受信任位置发现 `SKILL.md`。按需加载正文及资源。技能声明本身不能授权读取文件、启动脚本或调用工具 |
| [MCP 服务能力](https://modelcontextprotocol.io/docs/learn/server-concepts) | 提示模板可预填草稿，资源可作为上下文引用，工具显示参数及调用结果。标明所属服务 | 协商能力、认证并发现目录。分别处理 `prompts/get`、`resources/read`、`tools/call`。校验输入与可见范围，按当前用户权限决定能否执行 |
| [A2A 核心概念](https://a2a-protocol.org/latest/topics/key-concepts/)与[任务生命周期](https://a2a-protocol.org/latest/topics/life-of-a-task/) | 选择协作方及其声明的能力。直接答复显示消息，长任务显示进度、待补充信息和交付物 | 核验 Agent Card 的来源与目标服务。关联远端 `contextId` 和 `taskId`，跟踪状态、取消和交付物。远端声明的 skill 与本地技能包分开管理 |
| [AG-UI 事件](https://docs.ag-ui.com/concepts/events) | 当前答复、公开步骤、工具请求和结果，按运行归属显示 | 拆分传输帧，按会话与运行隔离事件。用 `messageId` 合并文本，用 `toolCallId` 关联工具参数和结果。只转发可展示信息 |
| [A2UI 消息](https://a2ui.org/concepts/messages/)与[组件目录](https://a2ui.org/concepts/catalogs/) | 在消息旁显示指标、修订表单和证据卡片，数据未齐时显示占位 | 为每个界面绑定受信任目录及所属运行。只解析允许的声明。按钮产生本地动作请求，宿主再核验目标、用户和参数 |

## 在 AxisKit 中接入

在展厅打开「扩展 → Agent 对话」，选择「空间复核助手」，点击「请求复核」。发送前可以修改文字和对象。点击「停止」只表示本地不再接收结果，远端任务取消需要单独的协议确认。用「新对话」替换本地示例会话。示例不保存聊天记录。

![Agent 对话与能力目录](chat.png)

```csharp
using Avalonia;
using AxisKit.Avalonia.Agents;
using AxisKit.Core.Agents.Hosting;

// host 由应用实现。toolsResult 是经宿主核准的一页 tools/list 的 result 对象。
var catalog = new AgentCatalog([
    new(AgentCapabilityKind.Skill, "local", "compare", "对比", "比较两次采样"),
    .. AgentDiscovery.FromMcpResult("studio", AgentCapabilityKind.McpTool, toolsResult),
    .. AgentDiscovery.FromAgentCard("reviewer", agentCardJson)
]);
var picker = new AgentCapabilityPicker { Catalog = catalog };
var chat = new AgentChatView { Conversation = new AgentConversation(threadId, catalog, host) };
chat.Bind(AgentChatView.CapabilityProperty,
    picker.GetObservable(AgentCapabilityPicker.SelectionProperty));
```

[完整展厅示例](../samples/Gallery/Catalog.Chat.cs)包含能力筛选、快捷建议、引用实体、新会话和流式回放。将控件放在有高度约束的区域。宿主在 UI 上下文创建会话、发送与停止。切换用户或授权范围时更换会话和目录，停掉旧流。视图卸载时解除订阅，是否停止请求由宿主决定。

### 宿主责任

1. 宿主把已筛选的候选项映射到 [AgentCatalog](../src/AxisKit.Core/Agents/Hosting/AgentCatalog.cs)。使用 `Skill`、`McpPrompt`、`McpResource`、`McpTool`、`A2ASkill` 区分类型。以 `(Kind, Source, Id)` 区分同名项，`Source` 使用本地登记的提供方标识。目录中只放可展示的摘要，避免写入令牌或完整连接串。
2. 为每个独立会话创建 [AgentConversation](../src/AxisKit.Core/Agents/Hosting/AgentConversation.cs)。通过 `SendAsync` 提交正文、实体引用与可选能力。每轮最多指定一项能力，历史只向后续请求传入已完成的轮次。宿主向外部服务发送前还应筛选必要字段，尤其在更换协作方时。
3. 实现 [IAgentHost.StreamAsync](../src/AxisKit.Core/Agents/Hosting/IAgentHost.cs)，每次返回一个完整的 AG-UI 事件 JSON。使用本轮的 `ThreadId` 和 `RunId`，依次传递开始、步骤或助手文本、结束或失败事件。助手消息依次使用 `TEXT_MESSAGE_START`、`TEXT_MESSAGE_CONTENT`、`TEXT_MESSAGE_END`。如上游使用 `TEXT_MESSAGE_CHUNK`，先转换成这三类事件。可在适配器内使用 [.NET 流式接口](https://learn.microsoft.com/en-us/dotnet/api/microsoft.extensions.ai.ichatclient.getstreamingresponseasync)，向下传递取消令牌。
4. 对话流负责文字与公开步骤。工具审批交给 [AgentSession](../src/AxisKit.Core/Agents/AgentSession.cs)，声明式界面交给 [A2UiSurface](../src/AxisKit.Core/Agents/A2UiSurface.cs)。宿主先分流，再将对应事件交给各自的模型。聊天文字不会触发工具执行。

### 支持边界

- `AgentDiscovery` 提取单页 MCP 结果的 tools、resources、prompts 或 A2A Agent Card 中的 skills。资源以 URI 区分，工具和提示以 name 区分。只读取展示元数据，忽略远端地址、图标和执行参数。输入上限为 65,536 个 UTF-16 码元、16 层 JSON、每页 256 项。原始响应需由宿主完成协议校验、脱敏及分页。Skill 使用宿主从可信清单提取的摘要。
- 每个会话保留最近 64 轮，单轮助手文本上限 65,536 个 UTF-16 码元。文本流要求非空答复。工具事件、截断、标识错配不会作为成功回答进入历史。取消后可立即新发一轮，已停止的数据流不会更新新一轮。流式更新期间显示纯文本，完成后使用[受限 Markdown](messaging.md) 渲染，复制保留原文。

[Agent 工作台](agent-workbench.md)介绍可选的 AxisKit.Hosting 适配器，覆盖技能目录读取、MCP、A2A 文本任务与模型文本流。宿主选择适配器并配置鉴权。公开展厅只使用合成数据。

## 接入前建议验证的场景

| 场景 | 应观察到的行为 |
| --- | --- |
| 两台服务都提供「查询」，发送前其中一台离线 | 确认来源与 ID，提示不可用，禁止按名称静默更换服务 |
| 选中 V-01 后发送，再把镜头移到 V-02 | 已发送消息仍引用 V-01。后续审批明确显示原目标，参数变化后重新确认 |
| A 轮停止后立即发送 B 轮，A 轮仍有迟到片段 | 保留 A 轮已显示的内容并标为停止。B 轮不拼接旧片段，远端任务的取消以服务回执为准 |
| 协作方要求补充资料，用户改为只发送摘要 | 明确展示接收方及将发送的内容。沿用对应远端任务身份，避免把本地全部历史一并转发 |
| 用户批准一次，服务超时 | 区分已批准和结果未知，先查原调用状态。重试不得重复产生写入 |
| 远端卡片请求未知动作或携带已过期对象 | 提示该动作不可用，不执行命令，仍可阅读其他答复与证据 |
