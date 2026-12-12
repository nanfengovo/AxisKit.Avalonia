using System.Runtime.CompilerServices;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Interactivity;
using Avalonia.Markup.Xaml;
using Avalonia.VisualTree;
using AxisKit.Avalonia.Agents;
using AxisKit.Avalonia.Controls;
using AxisKit.Avalonia.Forms;
using AxisKit.Core.Agents;

namespace CompatibilityProbe;

public sealed partial class ProbeApp : Application
{
    public override void Initialize() => AvaloniaXamlLoader.Load(this);

    [STAThread]
    public static void Main(string[] args)
    {
        if (args.Contains("--native") && RuntimeFeature.IsDynamicCodeSupported)
            throw new InvalidOperationException("The requested native probe is running under a JIT.");
        if (args.Contains("--trim") && JsonSerializer.IsReflectionEnabledByDefault)
            throw new InvalidOperationException("The trimmed probe must use reflection-free JSON.");

        AppBuilder.Configure<ProbeApp>().UseHeadless(new AvaloniaHeadlessPlatformOptions()).SetupWithoutStarting();

        using var http = new HttpClient();
        var chat = new AxisKit.Hosting.Chat.OpenAiCompatibleChatHost(http, new Uri("https://example.invalid/chat"), "demo");
        var conversation = new AxisKit.Core.Agents.Hosting.AgentConversation("sample", new([]), chat);
        if (conversation.Turns.Count != 0) throw new InvalidOperationException("New conversation must be empty.");
        var prompt = new AxisKit.Core.Agents.Diagnostics.PromptWorkspace { Template = "Hello {{name}}" };
        prompt.Values["name"] = "world";
        if (prompt.Render().Text != "Hello world") throw new InvalidOperationException("Prompt expansion failed.");

        var session = new AgentSession();
        session.Apply("""{"type":"RUN_STARTED","threadId":"t","runId":"r"}""");
        session.Apply("""{"type":"TOOL_CALL_START","toolCallId":"c","toolCallName":"preview"}""");
        session.Apply("""{"type":"TOOL_CALL_ARGS","toolCallId":"c","delta":"{\"limit\":2}"}""");
        session.Apply("""{"type":"TOOL_CALL_END","toolCallId":"c"}""");
        session.Apply("""
            {"type":"RUN_FINISHED","threadId":"t","runId":"r","outcome":{"type":"interrupt",
             "interrupts":[{"id":"i","reason":"tool_call","toolCallId":"c"}]}}
            """);

        var surface = new A2UiSurface();
        surface.Apply("""
            {"version":"1.0","createSurface":{"surfaceId":"demo",
             "catalogId":"https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json",
             "components":[{"id":"root","component":"Text","text":"Ready"}]}}
            """);
        try
        {
            surface.Apply("""
                {"version":"1.0","updateComponents":{"surfaceId":"demo",
                 "components":[{"id":"root","component":"Text","text":"a","t\u0065xt":"b"}]}}
                """);
            throw new InvalidOperationException("Duplicate JSON key was accepted.");
        }
        catch (JsonException)
        {
            if (surface.Root is not A2UiNode.Text { Value: "Ready" })
                throw new InvalidOperationException("Rejected updates must leave the old surface intact.");
        }

        var activity = new AgentActivityView { Session = session };
        var declarative = new A2UiView { Surface = surface };
        var field = new FormField { Label = "Name", IsRequired = true, Content = new Input() };
        var window = new Window
        {
            Width = 600, Height = 560,
            Content = new StackPanel { Children = { field, activity, declarative } }
        };
        window.Show();
        try
        {
            window.UpdateLayout();
            if (field.Validate() || !declarative.GetVisualDescendants().OfType<TextBlock>().Any(t => t.Text == "Ready"))
                throw new InvalidOperationException("Validation or declarative rendering failed.");

            var controls = activity.GetVisualDescendants();
            if (!controls.OfType<SelectableTextBlock>().Any(t => t.Text?.Contains("limit") == true))
                throw new InvalidOperationException("Missing rendered tool arguments.");
            var button = controls.OfType<ActionButton>().Single(b => b.Name == "Deny");
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            using var answer = JsonDocument.Parse(session.Tools.Single().Decision!.ToResumeJson());
            if (answer.RootElement[0].GetProperty("payload").GetProperty("approved").GetBoolean())
                throw new InvalidOperationException("Incorrect approval payload.");
            Console.WriteLine($"PASS  {AppContext.TargetFrameworkName}  dynamicCode={RuntimeFeature.IsDynamicCodeSupported}");
        }
        finally
        {
            window.Close();
        }
    }
}
