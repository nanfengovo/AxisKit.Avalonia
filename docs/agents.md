# 将 AG-UI 进度与 A2UI 界面组合到工作台

`AxisKit.Core.Agents` 接收完整的单条 JSON 消息。传输、拆分 SSE 帧、重连、认证、授权与动作回传由宿主处理。模型各自维护状态，可以独立使用，也可以在同一工作台上呈现。一个运行可关联多个界面，宿主负责建立运行与界面之间的可信映射。

## AG-UI 运行进度

```csharp
using AxisKit.Core.Agents;

var run = new AgUiRun();
run.Apply("""{"type":"RUN_STARTED","threadId":"demo","runId":"r1"}""");
run.Apply("""{"type":"STEP_STARTED","stepName":"校验输入"}""");
run.Apply("""{"type":"STEP_FINISHED","stepName":"校验输入"}""");
run.Apply("""{"type":"RUN_FINISHED","threadId":"demo","runId":"r1"}""");
```

每次运行创建独立的 `AgUiRun`。可订阅 `Changed`，读取 `Status`、`Steps`、`Error`，将每个步骤映射为 `FlowStep`，由宿主提供状态译文和 `Tone`。步骤快照不可变，按开始顺序排列。

| 输入事件 | 本地处理 |
| --- | --- |
| `RUN_STARTED` | 记录必需的 threadId、runId，状态变为 Running |
| `STEP_STARTED`、`STEP_FINISHED` | 按 stepName 配对。允许不同名称交错，同名步骤须先完成才可再次开始 |
| `RUN_FINISHED` | 要求相同 threadId 和 runId、所有步骤已关闭、outcome 省略或为 success |
| `RUN_ERROR` | 保留已完成的步骤，标记其余活动步骤失败，保留 message，运行终止 |

本实现覆盖 [AG-UI 生命周期事件](https://docs.ag-ui.com/concepts/events)。带 subagentRunId 的事件与其他类型返回 false，便于宿主交给另一处理器。单独使用 AgUiRun 时不处理工具中断、状态差量、消息拼接或工具调用。需要工具审批时使用下文的 AgentSession。运行结束后需换新实例。单次运行最多 512 步。步骤事件可缺少运行标识，宿主必须先按传输通道隔离运行。

## A2UI 1.0 界面

```csharp
using AxisKit.Avalonia.Agents;
using AxisKit.Core.Agents;

var surface = new A2UiSurface();
surface.Apply("""
    {"version":"1.0","createSurface":{
      "surfaceId":"inspection",
      "catalogId":"https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json",
      "dataModel":{"state":"校验完成"},
      "components":[
        {"id":"root","component":"Column","children":["detail","ok"]},
        {"id":"detail","component":"Text","text":{"@path":"/state"}},
        {"id":"ok","component":"Button","child":"label","action":{"event":{"name":"ack"}}},
        {"id":"label","component":"Text","text":"已阅"}
      ]
    }}
    """);

var view = new A2UiView { Surface = surface };
view.ActionRequested += (_, e) =>
{
    // 示例仅改变本地展示。实际提交前还需验证当前会话、目标及用户权限。
    if ((e.SurfaceId, e.SourceComponentId, e.Name) == ("inspection", "ok", "ack"))
        surface.Apply("""
            {"version":"1.0","updateDataModel":{"surfaceId":"inspection","path":"/state","value":"已记录"}}
            """);
};
```

将 view 放入可视树，并加载 AxisTheme。宿主需清楚标出内容来源。按钮文字和动作名均来自外部消息，不能作为授权凭证。原生按钮只触发本地 `ActionRequested`，宿主自行决定是否发送经验证的 [action 消息](https://a2ui.org/reference/messages/)。控件移出可视树时取消订阅，重新挂载后读取最新快照。已挂载的界面请在 Avalonia UI 线程按序调用 Apply。

### 支持范围

根据 [A2UI 1.0 协议](https://a2ui.org/specification/v1.0-a2ui/)、[消息格式](https://a2ui.org/specification/v1_0/agent_to_renderer.json) 和 [Basic Catalog](https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json) 实现以下受限子集。接入前应让生成端明确只输出此范围。

- 每个实例绑定一个 surfaceId，支持 createSurface、updateComponents、updateDataModel、deleteSurface。创建时显式指定 A2UiSurface.BasicCatalog。删除后丢弃此实例。
- root 为根组件。Column、Row 只接收静态 children 数组，Row 等宽分栏。Card 接收单个 child。Divider 只支持水平分隔线。
- Text 以纯文本渲染，支持 body、caption 和顶层字符串绑定，例如 `{"@path":"/state"}`。数据模型是字符串字典。省略 path 或使用 `/` 替换整个字典，单键写入 null 会删除该键。
- Button 只允许 Text 子项、default 或 primary 外观、`action.event.name`。缺少标签时按钮禁用。未到达的子项和数据以省略号占位。未知字段、非白名单组件、动态函数、远程资源、脚本、主题覆盖和 RPC 均被拒绝。
- 组件 ID、数据键、动作名以英文字母开头，后续允许英文字母、数字和下划线，至多 64 个字符。仅允许树形引用，不能共享子项或形成循环。每个界面最多 128 个组件、128 个数据键、16 层组件，单个文本最多 2048 个 UTF-16 码元。

两个模型均要求单写者按序调用。每条消息最多 65536 个 UTF-16 码元，JSON 深度至多 16。无效输入会抛出 JsonException，保留上一份有效快照。宿主可在边界捕获异常并提示用户重新同步。对输入、错误消息和动作日志进行脱敏后再记录。

## 测试

```sh
dotnet test tests/AxisKit.Tests --filter FullyQualifiedName~Agents
```

测试包含生命周期、运行隔离、增量装配、非法组件拒绝、快照保留、键盘激活、焦点恢复与过期按钮事件。

## 工具活动与用户确认

在展厅的智能界面示例中，先查看 `preview_table` 的参数，选择允许一次、拒绝或取消。界面保留决定及生成的 resume 片段。再选择接收模拟结果或模拟服务失败，观察工具结果与用户决定分别更新。重新演示会创建独立会话。所有数据在内存中生成。

### 设计依据

| 参考 | 对组件的具体影响 |
| --- | --- |
| [AG-UI 工具事件](https://docs.ag-ui.com/concepts/events) | 按 toolCallId 关联参数分片与结果。TOOL_CALL_END 仅关闭参数输入，收到 TOOL_CALL_RESULT 后才显示工具返回。 |
| [AG-UI 中断与恢复](https://docs.ag-ui.com/concepts/interrupts) | 以 threadId、runId、interruptId 和 toolCallId 关联选择。决定与结果分开，恢复时沿用线程并开启新的运行。 |
| [A2UI 事件与动作](https://a2ui.org/concepts/actions-and-functions/) | 声明式内容展示示例摘要。授权按钮来自宿主控制的本机组件，不能从远端 action 名称推断权限。 |
| [AI Elements Tool](https://elements.ai-sdk.dev/components/tool) 与 [Confirmation](https://elements.ai-sdk.dev/components/confirmation) | 参数和结果可折叠，审批请求首次出现时展开。决定后收起操作区，保留用户选择，等待宿主回传服务结果。 |
| [Ant Design X ThoughtChain](https://x.ant.design/components/thought-chain/) | 按运行步骤显示名称、状态与图标，只展示可观察到的操作，保留用户选择的展开状态。 |

### 组合方式

`AgentSession` 在同一线程内组合多次 `AgUiRun` 与工具调用。每个独立工作流创建一个实例。平台负责校验工具与用户权限、完成传输及执行。原生 `AgentActivityView` 使用 AxisTheme 的面板、文字、弱化文字与边框资源，深浅色模式下都会保留文字状态。控件挂载后应在 UI 线程顺序传入已脱敏的事件。

```csharp
using AxisKit.Core.Agents;
using AxisKit.Avalonia.Agents;

var session = new AgentSession();
var activity = new AgentActivityView { Session = session, Title = "生成预览" };
session.DecisionMade += (_, answer) =>
{
    // 在宿主验证会话、调用和用户权限。此处只生成本地数据。
    string resume = answer.ToResumeJson();
};

session.Apply("""{"type":"RUN_STARTED","threadId":"t","runId":"draft"}""");
session.Apply("""{"type":"TOOL_CALL_START","toolCallId":"c1","toolCallName":"preview_table"}""");
session.Apply("""{"type":"TOOL_CALL_ARGS","toolCallId":"c1","delta":"{\"limit\":2}"}""");
session.Apply("""{"type":"TOOL_CALL_END","toolCallId":"c1"}""");
session.Apply("""
    {"type":"RUN_FINISHED","threadId":"t","runId":"draft",
     "outcome":{"type":"interrupt","interrupts":[
       {"id":"i1","reason":"tool_call","toolCallId":"c1","message":"允许生成两行预览？"}
     ]}}
    """);
```

无头调用方可使用 `session.Decide("i1", AgentChoice.Deny)`。同一 interrupt 只接受一次回答，过期或重复的 ID 返回 false。组件不会主动调用服务端，也不会根据用户选择伪造结果。

| 选择 | resume 中的 status | payload |
| --- | --- | --- |
| 允许一次 | resolved | `{"approved":true}` |
| 拒绝 | resolved | `{"approved":false}` |
| 取消 | cancelled | 省略 |

宿主收到后续服务事件时，继续向同一实例传入新的 RUN_STARTED、原 toolCallId 的 TOOL_CALL_RESULT 及 RUN_FINISHED。失败传入 RUN_ERROR。结果以纯文本展示，收到结果不代表业务成功。可同时使用独立的 A2UiView 展示声明式摘要，完整示例见 [Catalog.Agent.cs](../samples/Gallery/Catalog.Agent.cs)。

### 约束

- 支持 START、ARGS、END、RESULT 四个明确的工具事件。单次会话最多 64 个调用和 512 个步骤，参数与结果各不超过 8192 个 UTF-16 码元。参数按顺序拼接，关闭时校验为 JSON 对象。未传参数按空对象处理。
- 此子集仅支持已关闭步骤的单个 tool_call 中断，以及固定的 approved 布尔决定。包含 responseSchema、expiresAt、多个中断、自定义原因的消息会被拒绝，宿主应转交支持这些能力的处理器。未实现中断持久化、跨进程恢复、参数编辑或自动执行。不要把本地选择当作服务端权限凭证。
- 上文单独使用的 AgUiRun 维持单运行语义。需要处理工具审批的宿主应把完整事件流交给 AgentSession，避免同时向多个处理器重复投递同一次审批。
