using System.Net;
using System.Text;
using System.Text.Json;
using AxisKit.Core.Agents;
using AxisKit.Core.Agents.Tools;
using AxisKit.Hosting.Mcp;

namespace AxisKit.Tests.Hosting.Mcp;

public sealed class McpClientTests
{
    private const string Init = """{"jsonrpc":"2.0","id":1,"result":{"protocolVersion":"2025-11-25","capabilities":{"tools":{}},"serverInfo":{"name":"local","version":"1"}}}""";
    private static ToolRequest Request(string source) =>
        new(new ToolDefinition(source, "estimate", """{"type":"object"}""", ToolRisk.ReadOnly), "{\n\"value\":7\n}");

    [Fact]
    public async Task StreamFramesPreserveBoundariesSkipNotificationsAndEscapeMultilineArguments()
    {
        using var output = new MemoryStream(Encoding.UTF8.GetBytes(Init + "\n" + """
            {"jsonrpc":"2.0","method":"notifications/tools/list_changed"}
            {"jsonrpc":"2.0","id":2,"result":{"tools":[{"name":"estimate"}]}}
            {"jsonrpc":"2.0","id":3,"result":{"content":[{"type":"text","text":"完成"}]}}
            """ + "\n"));
        using var input = new MemoryStream();
        await using var client = McpClient.ForStreams("fixture", output, input);
        await Assert.ThrowsAsync<InvalidOperationException>(() => client.ListToolsAsync());
        await client.InitializeAsync();
        Assert.Equal("estimate", (await client.ListToolsAsync()).GetProperty("tools")[0].GetProperty("name").GetString());
        await Assert.ThrowsAsync<ArgumentException>(() => client.CallToolAsync(Request("other")));
        var result = await client.CallToolAsync(Request("fixture"));
        Assert.Equal("完成", result.GetProperty("content")[0].GetProperty("text").GetString());
        var lines = Encoding.UTF8.GetString(input.ToArray()).Split('\n', StringSplitOptions.RemoveEmptyEntries);
        Assert.Equal(4, lines.Length);
        Assert.Contains("notifications/initialized", lines[1]);
        using var call = JsonDocument.Parse(lines[^1]);
        Assert.Equal("tools/call", call.RootElement.GetProperty("method").GetString());
        Assert.Equal(7, call.RootElement.GetProperty("params").GetProperty("arguments").GetProperty("value").GetInt32());
    }

    [Fact]
    public async Task StreamableHttpUsesSessionVersionCursorAndSse()
    {
        var handler = new LocalServer();
        using var http = new HttpClient(handler);
        await using var client = McpClient.ForHttp(http, new Uri("https://example.invalid/mcp"), "fixture");
        await client.InitializeAsync();
        var metadata = await client.ListToolsAsync(cursor: "page two");
        Assert.Equal("estimate", metadata.GetProperty("tools")[0].GetProperty("name").GetString());
        Assert.Equal("模拟", (await client.CallToolAsync(Request("fixture"))).GetProperty("content")[0].GetProperty("text").GetString());
        Assert.Equal(4, handler.Count);
    }

    [Fact]
    public async Task CancellationInvalidatesAnInterruptedSession()
    {
        var handler = new LocalServer { Block = true };
        using var http = new HttpClient(handler);
        await using var client = McpClient.ForHttp(http, new Uri("https://example.invalid/mcp"));
        await client.InitializeAsync();
        using var cts = new CancellationTokenSource();
        var pending = client.ListToolsAsync(cts.Token);
        await handler.Ready.Task.WaitAsync(TimeSpan.FromSeconds(2));
        cts.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => pending);
        await Assert.ThrowsAsync<InvalidOperationException>(() => client.ListToolsAsync());
    }

    [Theory]
    [InlineData("""{"jsonrpc":"2.0","id":9,"result":{}}""")]
    [InlineData("""{"jsonrpc":"2.0","id":2,"id":2,"result":{}}""")]
    [InlineData("""{"jsonrpc":"2.0","id":2,"method":"sampling/createMessage"}""")]
    public async Task RejectsMismatchedDuplicateAndRemoteRequests(string invalid)
    {
        using var output = new MemoryStream(Encoding.UTF8.GetBytes(Init + "\n" + invalid + "\n"));
        using var input = new MemoryStream();
        await using var client = McpClient.ForStreams("fixture", output, input);
        await client.InitializeAsync();
        await Assert.ThrowsAsync<InvalidDataException>(() => client.ListPromptsAsync());
    }

    [Fact]
    public async Task ErrorCodesAreExposedWithoutArbitraryServerDetails()
    {
        var error = """{"jsonrpc":"2.0","id":2,"error":{"code":-32601,"message":"private"}}""";
        using var output = new MemoryStream(Encoding.UTF8.GetBytes(Init + "\n" + error + "\n"));
        using var input = new MemoryStream();
        await using var client = McpClient.ForStreams("fixture", output, input);
        await client.InitializeAsync();
        var failure = await Assert.ThrowsAsync<McpRpcException>(() => client.ListResourcesAsync());
        Assert.Equal(-32601, failure.Code);
        Assert.DoesNotContain("private", failure.Message);
    }

    private sealed class LocalServer : HttpMessageHandler
    {
        public int Count;
        public bool Block;
        public readonly TaskCompletionSource Ready = new(TaskCreationOptions.RunContinuationsAsynchronously);
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Count++;
            Assert.Equal(HttpMethod.Post, request.Method);
            Assert.Equal(2, request.Headers.Accept.Count);
            using var doc = JsonDocument.Parse(await request.Content!.ReadAsStringAsync(token));
            var method = doc.RootElement.GetProperty("method").GetString();
            if (method == "initialize")
            {
                var response = Json(Init);
                response.Headers.Add("MCP-Session-Id", "session");
                return response;
            }
            Assert.Equal("session", request.Headers.GetValues("MCP-Session-Id").Single());
            Assert.Equal(McpClient.ProtocolVersion, request.Headers.GetValues("MCP-Protocol-Version").Single());
            if (method == "notifications/initialized") return new HttpResponseMessage(HttpStatusCode.Accepted);
            if (Block)
            {
                Ready.SetResult();
                await Task.Delay(Timeout.Infinite, token);
            }
            if (method == "tools/list")
            {
                Assert.Equal("page two", doc.RootElement.GetProperty("params").GetProperty("cursor").GetString());
                return Json("""{"jsonrpc":"2.0","id":2,"result":{"tools":[{"name":"estimate"}]}}""");
            }
            Assert.Equal("tools/call", method);
            return Json(":ping\r\n\r\n" + """
                event: message
                data: {"jsonrpc":"2.0","method":"notifications/progress"}

                data: {"jsonrpc":"2.0","id":3,
                data: "result":{"content":[{"type":"text","text":"模拟"}]}}
                """.ReplaceLineEndings("\r") + "\r\r", "text/event-stream");
        }
        private static HttpResponseMessage Json(string data, string mime = "application/json") =>
            new(HttpStatusCode.OK) { Content = new StringContent(data, Encoding.UTF8, mime) };
    }
}
