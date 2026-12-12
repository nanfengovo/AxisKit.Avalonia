# A2A 委派客户端

`AxisKit.Hosting.A2A.A2aClient` 支持 [A2A 1.0 HTTP+JSON 绑定](https://a2a-protocol.org/v1.0.0/specification/)的非流式文本子集。库目标为 .NET 8 与 .NET 10，独立于 Avalonia。展厅采用合成数据，不会连接这些服务。

宿主为每个可信来源提供独立的认证客户端。使用 HTTPS，只有本机回环地址允许 HTTP。必须禁用自动重定向，并由宿主设置符合本地策略的超时、认证和取消令牌。客户端不会采用远端卡片返回的地址，不会读取产出物链接。使用者需验证卡片、用户与拟委派内容，明确授权后才调用发送方法。

```csharp
using AxisKit.Hosting.A2A;

using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false })
{
    BaseAddress = trustedEndpoint,
    Timeout = TimeSpan.FromSeconds(30)
};
var peer = new A2aClient(http, "reviewer");
var profile = await peer.GetAgentCardAsync(token);
// 宿主完成身份和参数复核后，再执行以下发送。
var reply = await peer.SendMessageAsync(approvedText, returnImmediately: true, cancellationToken: token);
if (reply is A2aMessage direct)
    Console.WriteLine(direct.Text);
else if (reply is A2aTask task)
{
    var snapshot = task.IsTerminal ? task : await peer.GetTaskAsync(task.Id, token);
    Console.WriteLine(snapshot.State);
}
```

| 操作 | 线路与结果 |
| --- | --- |
| `GetAgentCardAsync` | 从配置来源的根路径 `/.well-known/agent-card.json` 读取展示信息，转换成 `AgentProfile`。来源 ID 由宿主分配 |
| `SendMessageAsync` | 在配置的 API 前缀下 POST `message:send`，默认等待任务进入终态或需要补充内容。可带上一次的 `contextId` 和 `taskId` 继续对话。直接答复与任务分别建模 |
| `GetTaskAsync` | GET `tasks/{id}`。解析任务状态、状态消息与文本产出物，校验返回的任务 ID |
| `CancelTaskAsync` | POST `tasks/{id}:cancel`。以响应中明确的 `A2aTaskState.Canceled` 作为取消成功的依据 |

停止本地 HTTP 等待不会撤回远端工作。不要自动重发中断的委派。跨来源保存任务时，应联合使用来源、上下文及任务 ID。授权变化时重新检查来源和任务归属。展示 `ArtifactRevision.FileName` 时视为非可信文本，不得直接作为本地文件路径。

响应总量上限 1 MiB，卡片沿用能力目录的 65,536 码元限制。请求接受 `text/plain`，仅处理文本部件。文件、二进制、富数据、订阅、服务推送和 JSON-RPC 不在当前适配范围。HTTP 错误与非法协议响应以异常交回宿主，库不会伪造完成状态。测试通过隔离的 `HttpMessageHandler` 检查往返格式，未对真实远端做互操作认证。
