using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Interactivity;
using Avalonia.VisualTree;
using AxisKit.Avalonia.Agents;
using AxisKit.Avalonia.Controls;
using AxisKit.Avalonia.Feedback;
using AxisKit.Core.Agents;
using AxisKit.Core.Agents.Tools;

namespace AxisKit.Tests.Agents.Tools;

public sealed class ToolManagementTests
{
    private static readonly ToolDefinition Read = new("local", "sample",
        """{"type":"object","properties":{"n":{"type":"integer","minimum":1}},"required":["n"],"additionalProperties":false}""",
        ToolRisk.ReadOnly);

    [Fact]
    public void SkillDependenciesRemainValidAndMetadataIsNeverExecuted()
    {
        var skill = SkillManifest.Parse("""
            ---
            name: preview
            description: >
              local
              skill
            metadata:
              version: "1.1"
              dependencies: [base]
            ---
            plain text
            """);
        Assert.Equal("1.1", skill.Version);
        Assert.Equal("local skill", skill.Description);
        Assert.Equal("plain text", skill.Instructions);
        var catalog = new SkillRegistry();
        catalog.Add(skill);
        Assert.Throws<InvalidOperationException>(() => catalog.Install(skill.Name));
        catalog.Add(new("base", "test", "1", [], ""));
        catalog.Install("base");
        catalog.Install("preview");
        Assert.Throws<InvalidOperationException>(() => catalog.SetEnabled("preview", true));
        catalog.SetEnabled("base", true);
        catalog.SetEnabled("preview", true);
        Assert.Throws<InvalidOperationException>(() => catalog.SetEnabled("base", false));
        Assert.Throws<InvalidOperationException>(() => catalog.Uninstall("base"));
    }

    [Fact]
    public async Task LateProbeCannotReplaceEditedEndpoint()
    {
        var registry = new McpRegistry();
        var endpoint = new McpServer("x", McpTransport.StreamableHttp, "https://example.invalid/a");
        registry.Save(endpoint);
        var gate = new TaskCompletionSource<int>();
        var task = registry.ProbeAsync("x", (_, _) => gate.Task);
        Assert.Equal(McpHealth.Checking, registry.Entries.Single().Health);
        registry.Save(endpoint with { Target = "https://example.invalid/b" }, "x");
        gate.SetResult(4);
        await task;
        Assert.Equal(McpHealth.Unknown, registry.Entries.Single().Health);
        Assert.Throws<ArgumentException>(() => registry.Save(endpoint with { Target = "https://example.invalid/?token=test" }, "x"));
    }

    [Theory]
    [InlineData("{}")]
    [InlineData("""{"n":0}""")]
    [InlineData("""{"n":1,"unused":false}""")]
    [InlineData("""{"n":1,"n":2}""")]
    [InlineData("""{"n":"1"}""")]
    public void InvalidArgumentsCannotReachHost(string arguments) =>
        Assert.Throws<JsonException>(() => new ToolRequest(Read, arguments));

    [Fact]
    public void SessionConsentBindsSourceArgumentsSchemaAndRisk()
    {
        var policy = new PermissionPolicy();
        var read = new ToolRequest(Read, """{"n":1}""");
        Assert.True(policy.Decide(read, PermissionScope.Session));
        Assert.True(policy.Allows(new ToolRequest(Read, read.ArgumentsJson)));
        Assert.False(policy.Allows(new ToolRequest(Read, """{"n":2}""")));
        Assert.False(policy.Allows(new ToolRequest(Read with { Source = "other" }, read.ArgumentsJson)));
        Assert.False(policy.Allows(new ToolRequest(Read with { InputSchema = """{"type":"object"}""" }, read.ArgumentsJson)));
        var high = new ToolRequest(Read with { Risk = ToolRisk.High }, read.ArgumentsJson);
        Assert.False(policy.Decide(high, PermissionScope.Session, true));
        Assert.False(policy.Decide(high, PermissionScope.Once));
        Assert.True(policy.Decide(high, PermissionScope.Once, true));
        policy.RevokeAll();
        Assert.False(policy.Allows(read));
    }

    [AvaloniaFact]
    public void BrowserTracksSkillLifecycleAndServerEditsWhileMounted()
    {
        var registry = new SkillRegistry();
        var servers = new McpRegistry();
        registry.Add(new("sample", "sample skill", "1", [], "instructions"));
        var skills = new SkillBrowser { Registry = registry };
        var list = new McpServerList { Servers = servers };
        var host = new FeedbackHost { Content = new StackPanel { Children = { skills, list } } };
        var window = new Window { Content = host, Width = 860, Height = 680, Classes = { "axis" } };
        window.Show();
        try
        {
            void Click(string caption)
            {
                window.UpdateLayout();
                skills.GetVisualDescendants().OfType<ActionButton>().Single(x => Equals(x.Content, caption))
                    .RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            }
            Click("安装");
            Click("启用");
            Assert.True(skills.Selected!.Enabled);
            Click("停用");
            Click("卸载");
            Assert.False(skills.Selected!.Installed);
            servers.Save(new("studio", McpTransport.Stdio, "fixture"));
            window.UpdateLayout();
            Assert.Contains(list.GetVisualDescendants().OfType<TextBlock>(), t => t.Text == "studio");
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public async Task DialogCancellationDoesNotInvokeAndConfirmationUsesSnapshot()
    {
        var calls = 0;
        var view = new ToolInspector
        {
            Tool = Read, ArgumentsJson = """{"n":1}""",
            InvokeAsync = (request, _) => { calls++; return Task.FromResult(request.ArgumentsJson); }
        };
        var host = new FeedbackHost { Content = view };
        var window = new Window { Content = host, Width = 780, Height = 580, Classes = { "axis" } };
        window.Show();
        try
        {
            void Click(string caption) => window.GetVisualDescendants().OfType<ActionButton>()
                .Single(x => Equals(x.Content, caption)).RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Click("调试调用");
            window.UpdateLayout();
            Assert.True(host.IsPromptOpen);
            host.CancelPrompt();
            for (var i = 0; i < 50 && !window.GetVisualDescendants().OfType<ActionButton>()
                .Single(b => Equals(b.Content, "调试调用")).IsVisible; i++) await Task.Delay(5);
            Assert.Equal(0, calls);
            Click("调试调用");
            window.UpdateLayout();
            Click("允许");
            for (var i = 0; i < 50 && calls == 0; i++) await Task.Delay(5);
            Assert.Equal(1, calls);
            Assert.Equal(view.ArgumentsJson, view.Result);

            var pending = new TaskCompletionSource<string>(TaskCreationOptions.RunContinuationsAsynchronously);
            view.InvokeAsync = (_, _) => { calls++; return pending.Task; };
            Click("调试调用");
            window.UpdateLayout();
            Click("允许");
            for (var i = 0; i < 50 && calls < 2; i++) await Task.Delay(5);
            Assert.Equal(2, calls);
            view.ArgumentsJson = """{"n":2}""";
            pending.SetResult("stale");
            for (var i = 0; i < 50 && !window.GetVisualDescendants().OfType<ActionButton>()
                .Single(b => Equals(b.Content, "调试调用")).IsVisible; i++) await Task.Delay(5);
            Assert.Null(view.Result);
        }
        finally { window.Close(); }
    }
}
