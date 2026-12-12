using System.Net;
using System.Text.Json;
using AxisKit.Hosting.A2A;

namespace AxisKit.Tests.Hosting.A2A;

public sealed class A2aClientTests
{
    private sealed class Stub(params string[] responses) : HttpMessageHandler
    {
        public List<(HttpMethod Method, string Url, string? Json)> Calls { get; } = [];
        protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken token)
        {
            Assert.Equal("1.0", Assert.Single(request.Headers.GetValues("A2A-Version")));
            Assert.Equal("sample.invalid", request.RequestUri!.Host);
            var json = request.Content == null ? null : await request.Content.ReadAsStringAsync(token);
            var body = responses[Calls.Count];
            Calls.Add((request.Method, request.RequestUri.PathAndQuery, json));
            return new HttpResponseMessage(HttpStatusCode.OK) { Content = new StringContent(body) };
        }
    }

    private static HttpClient Http(Stub stub) => new(stub) { BaseAddress = new Uri("https://sample.invalid/v1") };

    [Fact]
    public async Task CardMetadataCannotChangeTrustedDestinationAndMessagesRoundTrip()
    {
        var stub = new Stub(
            """{"name":"Sample","version":"1","description":"Test","url":"https://other.invalid","skills":[{"id":"a","name":"Check"}]}""",
            """{"message":{"messageId":"reply","role":"ROLE_AGENT","parts":[{"text":"one"},{"text":" two"}]}}""");
        using var http = Http(stub);
        var client = new A2aClient(http, "assistant");
        var profile = await client.GetAgentCardAsync();
        Assert.Equal("assistant", Assert.Single(profile.Skills).Source);
        const string prompt = "line\nwith \"quotes\"";
        var response = Assert.IsType<A2aMessage>(await client.SendMessageAsync(prompt));
        Assert.Equal("one two", response.Text);
        Assert.Equal("/.well-known/agent-card.json", stub.Calls[0].Url);
        Assert.Equal("/v1/message:send", stub.Calls[1].Url);
        Assert.Equal(HttpMethod.Post, stub.Calls[1].Method);
        using var doc = JsonDocument.Parse(stub.Calls[1].Json!);
        Assert.Equal(prompt, doc.RootElement.GetProperty("message").GetProperty("parts")[0].GetProperty("text").GetString());
    }

    [Fact]
    public async Task NonBlockingDelegationAndPollingReturnTextArtifactsAndDoNotClaimUnconfirmedCancellation()
    {
        const string working = """{"id":"w","contextId":"c","status":{"state":"TASK_STATE_WORKING"}}""";
        var stub = new Stub("{\"task\":" + working + "}", working,
            """{"id":"w","contextId":"c","status":{"state":"TASK_STATE_COMPLETED","message":{"parts":[{"text":"done"}]}},"artifacts":[{"artifactId":"r","name":"result.txt","parts":[{"text":"Result"}]}]}""");
        using var http = Http(stub);
        var client = new A2aClient(http, "assistant");
        var response = Assert.IsType<A2aTask>(await client.SendMessageAsync("check", "c", "w", true));
        Assert.False(response.IsTerminal);
        Assert.Contains("\"returnImmediately\":true", stub.Calls[0].Json!);
        Assert.Contains("\"taskId\":\"w\"", stub.Calls[0].Json!);
        Assert.Equal(A2aTaskState.Working, (await client.CancelTaskAsync("w")).State);
        Assert.Equal("/v1/tasks/w:cancel", stub.Calls[1].Url);
        Assert.Equal(HttpMethod.Post, stub.Calls[1].Method);
        var final = await client.GetTaskAsync("w");
        Assert.Equal(HttpMethod.Get, stub.Calls[2].Method);
        Assert.Equal("/v1/tasks/w", stub.Calls[2].Url);
        Assert.True(final.IsTerminal);
        Assert.Equal("done", final.Detail);
        Assert.Equal("Result", Assert.Single(final.Artifacts).Text);
    }

    [Theory]
    [InlineData("""{"id":"wrong","contextId":"c","status":{"state":"TASK_STATE_COMPLETED"}}""")]
    [InlineData("""{"id":"w","contextId":"c","status":{"state":"TASK_STATE_UNKNOWN"}}""")]
    [InlineData("""{"id":"w","contextId":"c","status":{"state":"TASK_STATE_WORKING","message":{"parts":[{"url":"https://other.invalid"}]}}}""")]
    [InlineData("""{"id":"z","id":"w","contextId":"c","status":{"state":"TASK_STATE_WORKING"}}""")]
    public async Task RejectsAmbiguousOrUnsupportedResults(string response)
    {
        using var http = Http(new(response));
        var client = new A2aClient(http, "assistant");
        await Assert.ThrowsAsync<JsonException>(() => client.GetTaskAsync("w"));
    }

    [Fact]
    public async Task ValidatesTransportAndPathsAndBoundsResponseSize()
    {
        var stub = new Stub(new string('x', 1_048_577));
        using var http = Http(stub);
        var client = new A2aClient(http, "assistant");
        await Assert.ThrowsAsync<ArgumentException>(() => client.GetTaskAsync(".."));
        Assert.Empty(stub.Calls);
        await Assert.ThrowsAsync<InvalidDataException>(() => client.GetTaskAsync("w"));
        using var remote = new HttpClient(new Stub()) { BaseAddress = new Uri("http://sample.invalid") };
        Assert.Throws<ArgumentException>(() => new A2aClient(remote, "assistant"));
    }
}
