# 可选宿主包中的 MCP 客户端

`AxisKit.Hosting.Mcp.McpClient` 位于 [AxisKit.Hosting](../src/AxisKit.Hosting/Mcp/)，不引用 Avalonia。公开浏览器展厅没有引用此包。先由应用验证服务身份、目标地址、本地程序和参数，再建立一个会话。不要把远端卡片、提示词或用户自由输入直接用作可执行路径、启动参数或网络目标。

## 建立会话

```csharp
using AxisKit.Hosting.Mcp;
using AxisKit.Core.Agents.Hosting;

using var http = new HttpClient(new HttpClientHandler { AllowAutoRedirect = false });
await using var client = McpClient.ForHttp(http, approvedEndpoint, source: "studio");
using var timeout = new CancellationTokenSource(TimeSpan.FromSeconds(15));
var token = timeout.Token;
var info = await client.InitializeAsync(token);
var page = await client.ListToolsAsync(token);
var items = AgentDiscovery.FromMcpResult(client.Source, AgentCapabilityKind.McpTool, page.GetRawText());
```

应用保有 HttpClient 所有权。用专属实例配置身份验证和传输策略，禁用自动重定向，明确限定允许的服务。地址限无内嵌凭据、查询和片段的 HTTPS 或本机 HTTP。超时应包括读取整个响应。服务器通告能力后再调用对应方法，翻页时将返回的 nextCursor 传给列表方法的 cursor 参数。AgentDiscovery 接受的元数据页比传输帧更小，必要时由宿主先筛选、脱敏和拆分。

若使用标准输入输出，将创建客户端的一行替换为以下内容。

```csharp
await using var client = McpClient.StartStdio(approvedAbsolutePath, approvedArguments, "studio");
```

启动参数逐项传给本机可执行文件，不进入 Shell。子进程不继承应用的环境变量，Windows 仅保留 SystemRoot。需特定环境的服务可由宿主启动，使用 `McpClient.ForStreams(source, serverOutput, serverInput)`，两条流及进程均由宿主关闭。组件不会启动展厅中配置的服务，也不提供进程沙箱。

## 参数核对与调用

将服务器的工具名和输入 Schema 映射到本地 ToolDefinition，风险级别由本地可信策略决定。将以下委托赋给 [ToolInspector](agent-tools.md) 的 InvokeAsync。授权函数由宿主实现，应使用当前身份、注册表和实际参数重新核验。

```csharp
inspector.InvokeAsync = async (request, ct) =>
{
    if (!await authorize(request, ct)) throw new UnauthorizedAccessException();
    var result = await client.CallToolAsync(request, ct);
    var failed = result.TryGetProperty("isError", out var flag) && flag.GetBoolean();
    return failed ? "工具报告执行失败" : redactForDisplay(result);
};
```

客户端比较来源标识，避免将某个服务器的参数误发给另一个来源。来源相同不能代替鉴权。服务器响应按不可信数据处理，先检查 isError 再呈现经审查的内容。JSON-RPC 错误只公开数值码，避免将服务端错误原文直接写入日志。

## 协议边界

- 对照 MCP 2025-11-25 [生命周期](https://modelcontextprotocol.io/specification/2025-11-25/basic/lifecycle)和[传输](https://modelcontextprotocol.io/specification/2025-11-25/basic/transports)，仅接受该协议版本，支持初始化、initialized 通知、[工具列表及调用](https://modelcontextprotocol.io/specification/2025-11-25/server/tools)、资源列表及读取、提示模板列表及获取。
- 标准输入输出使用 UTF-8 单行 JSON-RPC。Streamable HTTP 支持 POST 的 JSON 或 SSE 响应、会话标识和版本头。通知可穿插，服务端主动请求会拒绝。单次响应限 2 MiB，嵌套上限 32 层，按会话串行处理，禁止自动重试写入。
- 取消仅停止本地等待，不保证远端任务已取消。传输中断、超时或协议错误后，请释放客户端并重新建立会话。调用方负责关闭远端 HTTP 会话。未实现后台 GET、断线重放、OAuth 流程、双向采样、任务扩展和订阅。
- [隔离测试](../tests/AxisKit.Tests/Hosting/Mcp/McpClientTests.cs)使用内存管道和模拟 HttpMessageHandler，不依赖外部服务。
