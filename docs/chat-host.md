# 文本模型与会话存储

`AxisKit.Hosting.Chat` 是可选的桌面或服务端宿主适配器。浏览器公开展厅不引用该包。服务密钥只能由可信宿主保管。

## Chat Completions 文本流

```csharp
using AxisKit.Core.Agents.Hosting;
using AxisKit.Core.Agents.Messaging;
using AxisKit.Hosting.Chat;

// client 已由应用配置鉴权、超时与重定向策略。endpoint 是完整的 Chat Completions 地址。
var host = new OpenAiCompatibleChatHost(client, endpoint, model);
var catalog = new AgentCatalog([]);
var session = new AgentConversation("support", catalog, host);
await session.SendAsync(new("请整理这段说明", []), cancellationToken: cancellationToken);
```

- 应用注入并管理 HttpClient、地址和模型名。仅接受 HTTPS 或本机环回 HTTP。固定允许的目标，建议关闭自动重定向。不要接收模型输出或远端卡片提供的地址。
- 按 [Chat Completions 流式接口](https://platform.openai.com/docs/api-reference/chat-streaming) 发送已完成的纯文本历史和本次问题。选择的技能、工具、实体引用或包含这些上下文的历史需要独立适配。该客户端会在发送前拒绝它们。
- 逐个处理 text/event-stream 事件，支持 CR、LF、CRLF 及多行 data。每个事件至多 65,536 个 UTF-16 码元。支持一个助手文本选择，收到 finish_reason 为 stop 且以 [DONE] 正常结束才视为完成。意外的工具调用、流中断、无回答及其他结束原因均导致失败。
- 在 AgentChatView 使用前将 session 赋给 Conversation。宿主按需设置取消令牌与整体截止时间。取消会关闭本次响应流，远端计费或任务状态由服务提供方决定。

## 本地保存与恢复

```csharp
var index = new ConversationIndex([new("support", "说明整理", "今天")]);
var workspace = new ConversationWorkspace(index,
    new Dictionary<string, AgentConversation> { ["support"] = session });
await ConversationStore.SaveAsync(path, workspace, cancellationToken);
var restored = await ConversationStore.LoadAsync(path, catalog, host, cancellationToken);
var active = restored.Sessions[restored.Index.SelectedId!];
```

传入当前用户独占、已存在目录内的文件路径。存储格式为**明文 JSON**，包含索引、选中项、消息、实体、步骤和能力元数据。文件不包含客户端凭据、上传字节或未提交草稿。敏感数据需要宿主脱敏和加密，切换用户应更换存储路径。此 API 只用于可信本地数据。

写入前等待所有请求结束或显式停止。采用同目录临时文件替换，单文件限 16 MiB，应用应串行化写入。载入后按原始 ID 恢复会话和最多 64 轮消息，校验能力目录及请求状态。丢失或变更的能力必须先由调用方处理，不会自动重放模型请求。未加载历史的索引条目允许不包含对应 session。
