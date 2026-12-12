using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using Avalonia.VisualTree;
using AxisKit.Avalonia.Agents;
using AxisKit.Avalonia.Controls;
using AxisKit.Core.Agents;
using Gallery;

namespace AxisKit.Tests.Agents;

public sealed class IntelligenceTests
{
    private const string Create = """
        {"version":"1.0","createSurface":{"surfaceId":"review","catalogId":"urn:axiskit:catalog:review:1"}}
        """;
    private const string Update = """
        {"version":"1.0","updateComponents":{"surfaceId":"review","components":[
          {"id":"root","component":"Column","children":["metric","patch","source","entity"]},
          {"id":"metric","component":"MetricDiffCard","title":"Cost","target":"t","before":"11","after":"9"},
          {"id":"patch","component":"ParameterPatchCard","title":"Size","target":"size","before":"2","after":"3"},
          {"id":"source","component":"CitationCard","title":"Trace","target":"abc","excerpt":"Sample"},
          {"id":"entity","component":"EntityActionCard","title":"Node","target":"vertex","summary":"First"}]}}
        """;

    [Fact]
    public void ExtensionNeedsBothHostOptInAndMatchingCatalog()
    {
        var basic = new A2UiSurface();
        var local = A2UiSurface.CreateLocal();
        var original = Create.Replace(A2UiSurface.LocalCatalog, A2UiSurface.BasicCatalog);
        Assert.Throws<JsonException>(() => basic.Apply(Create));
        Assert.Throws<JsonException>(() => local.Apply(original));
        basic.Apply(original);
        Assert.Throws<JsonException>(() => basic.Apply(Update));
        local.Apply(Create);
        local.Apply(Update);
        var previous = local.Root;
        Assert.Throws<JsonException>(() => local.Apply(Update.Replace("CitationCard", "Browser")));
        Assert.Throws<JsonException>(() => local.Apply(Update.Replace("\"excerpt\"", "\"action\":\"allow\",\"excerpt\"")));
        Assert.Same(previous, local.Root);
    }

    [Fact]
    public void DraftFiltersAtCaretWithoutTreatingEmailAsAnEntity()
    {
        var draft = new AgentDraft();
        AgentEntity[] entities = [new("aa", "Alice"), new("bb", "Bob")];
        Assert.Empty(draft.Suggest("user@abc", 8, entities, []));
        var pick = Assert.Single(draft.Suggest("Hi @al rest", 6, entities, []));
        Assert.Equal((3, 6), (pick.Start, pick.End));
        Assert.True(draft.Mention(pick.Entity!));
        Assert.False(draft.Mention(pick.Entity!));
        Assert.Equal("bb", Assert.Single(draft.Suggest("@", 1, entities, [])).Entity!.Id);
        Assert.Equal("/help", Assert.Single(draft.Suggest("/he", 3, [], ["help", "view"])).Label);
    }

    [Fact]
    public void RiskPolicyFailsClosedAndApprovalIsSingleUse()
    {
        var policy = new Dictionary<string, ToolRisk> { ["lookup"] = ToolRisk.ReadOnly, ["save"] = ToolRisk.Write };
        var read = new ToolReview("r", "lookup", "", [], policy);
        Assert.False(read.Decide(AgentChoice.Approve));
        Assert.Null(read.Decision);
        var elevated = new ToolReview("x", "lookup", "", [new("n", "1", "2")], policy);
        Assert.Equal(ToolRisk.High, elevated.Risk);
        var unknown = new ToolReview("x", "other", "", [], policy);
        Assert.Equal(ToolRisk.High, unknown.Risk);
        Assert.False(unknown.Decide(AgentChoice.Approve));
        Assert.True(unknown.Decide(AgentChoice.Approve, true));
        Assert.False(unknown.Decide(AgentChoice.Deny));
        Assert.Equal(AgentChoice.Approve, unknown.Decision?.Choice);
    }

    [Fact]
    public void StateCopiesBothSidesAndReportsAddedChangedAndRemovedKeys()
    {
        var values = new Dictionary<string, string> { ["old"] = "1", ["name"] = "first" };
        var original = new SharedStateSnapshot(values);
        values.Remove("old");
        values["name"] = "next";
        values["added"] = "3";
        var next = new SharedStateSnapshot(values, original);
        values.Clear();
        Assert.Equal("first", original.Values["name"]);
        Assert.Equal("next", next.Values["name"]);
        Assert.Contains(new ParameterChange("old", "1", null), next.Rows);
        Assert.Contains(new ParameterChange("added", null, "3"), next.Rows);
        Assert.Contains(new ParameterChange("name", "first", "next"), next.Rows);
    }

    [AvaloniaFact]
    public void ComposerRoutesSuggestionsSendAndStop()
    {
        var composer = new AgentComposer { Entities = [new("id", "One")], Commands = ["run"] };
        var window = new Window { Classes = { "axis" }, Content = composer, Width = 480, Height = 280 };
        window.Show();
        try
        {
            void Click(string name) => composer.FindControl<ActionButton>(name)!.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            void Enter()
            {
                window.KeyPressQwerty(PhysicalKey.Enter, RawInputModifiers.None);
                window.KeyReleaseQwerty(PhysicalKey.Enter, RawInputModifiers.None);
            }
            var messages = new List<AgentPrompt>();
            var stops = 0;
            composer.Submitted += (_, message) => messages.Add(message);
            composer.StopRequested += (_, _) => stops++;
            Click("AddReference");
            Enter();
            Assert.Equal("id", Assert.Single(composer.Mentions).Id);
            Click("AddCommand");
            Enter();
            Assert.Equal("/run ", composer.Text);
            Enter();
            Assert.True(composer.IsRunning);
            Assert.Empty(composer.Mentions);
            Assert.Equal("/run", Assert.Single(messages).Text);
            Assert.Equal("id", Assert.Single(messages[0].Entities).Id);
            Click("Submit");
            Assert.Equal(1, stops);
            Assert.False(composer.IsRunning);
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void ComposerReconcilesReplacedAndMutatedCandidatesAndKeepsManualMode()
    {
        var a = new AgentEntity("a", "A");
        var b = new AgentEntity("b", "B");
        var composer = new AgentComposer { Entities = [a] };
        var messages = new List<AgentPrompt>();
        composer.Submitted += (_, message) => messages.Add(message);
        var send = composer.FindControl<ActionButton>("Submit")!;
        void Send()
        {
            composer.Text = "Inspect";
            send.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            composer.IsRunning = false;
        }

        composer.Mention(a);
        var options = new List<AgentEntity> { b };
        composer.Entities = options;
        Assert.Empty(composer.Mentions);
        Assert.Empty(composer.FindControl<WrapPanel>("Chips")!.Children);
        composer.Mention(a);
        Send();
        Assert.Empty(messages[0].Entities);

        composer.Mention(b);
        options[0] = a;
        Send();
        Assert.Empty(messages[1].Entities);
        composer.Mention(a);
        composer.Entities = [a with { Label = "Renamed" }];
        Assert.Equal("Renamed", Assert.Single(composer.Mentions).Label);
        composer.Entities = [];
        Assert.Empty(composer.Mentions);
        composer.Mention(b);
        Send();
        Assert.Equal(b, Assert.Single(messages[2].Entities));
    }

    [AvaloniaFact]
    public void HighRiskNeedsConfirmationAndReadOnlyJustExpands()
    {
        var policy = new Dictionary<string, ToolRisk> { ["inspect"] = ToolRisk.ReadOnly };
        var card = new ToolApprovalCard { Review = new ToolReview("a", "inspect", "No changes", [], policy) };
        var window = new Window { Content = card, Width = 420, Height = 300 };
        window.Show();
        try
        {
            var decisions = new List<ToolDecision>();
            card.Decided += (_, answer) => decisions.Add(answer);
            var disclosure = Assert.Single(card.GetVisualDescendants().OfType<ActionButton>());
            disclosure.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Empty(decisions);
            card.Review = new ToolReview("b", "unknown", "Check", [new("n", "1", "2")], policy);
            window.UpdateLayout();
            var allow = card.GetVisualDescendants().OfType<ActionButton>().Single(a => Equals(a.Content, "允许一次"));
            Assert.False(allow.IsEnabled);
            allow.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Empty(decisions);
            card.GetVisualDescendants().OfType<CheckBox>().Single().IsChecked = true;
            Assert.True(allow.IsEnabled);
            allow.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            allow.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(new ToolDecision("b", AgentChoice.Approve), Assert.Single(decisions));
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void GalleryReviewRequiresASeparateDecisionAndEvidenceSelectsItsTrace()
    {
        var window = new CatalogWindow { Width = 1120, Height = 850 };
        window.Show();
        try
        {
            window.Navigate("agent");
            window.UpdateLayout();
            T Part<T>() where T : Control => window.GetVisualDescendants().OfType<T>().First();
            void Click(Button button)
            {
                button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                window.UpdateLayout();
            }
            var approval = Part<ToolApprovalCard>();
            var old = approval.GetVisualDescendants().OfType<ActionButton>().Single(a => Equals(a.Content, "允许一次"));
            var patch = Part<ParameterPatchCard>();
            patch.GetVisualDescendants().OfType<TextBox>().Single().Text = "22";
            Dispatcher.UIThread.RunJobs();
            Click(patch.Trigger);
            Assert.Equal("22 s", Assert.Single(approval.Review!.Changes).After);
            Click(old);
            Assert.Null(approval.Review.Decision);
            Click(approval.GetVisualDescendants().OfType<ActionButton>().Single(a => Equals(a.Content, "允许一次")));
            Assert.Equal("22 s", Part<SharedStateView>().Snapshot!.Values["采样间隔"]);
            Click(Part<CitationCard>().Trigger);
            Assert.Equal("sim_042", Part<TraceViewer>().SelectedEntry?.Correlation);
            var send = Part<AgentComposer>().FindControl<ActionButton>("Submit")!;
            Part<AgentComposer>().Text = "/调整采样 999";
            Click(send);
            Assert.False(Part<AgentComposer>().IsRunning);
            Assert.Equal("/调整采样 999", Part<AgentComposer>().Text);
            Part<AgentComposer>().Text = "/调整采样 15";
            Click(send);
            Assert.True(Part<AgentComposer>().IsRunning);
            Assert.NotEmpty(window.GetVisualDescendants().OfType<Skeleton>());
            Click(send);
            Assert.False(Part<AgentComposer>().IsRunning);
            Assert.Equal("22 s", Part<SharedStateView>().Snapshot!.Values["采样间隔"]);

            var composer = Part<AgentComposer>();
            composer.Text = "/调整采样 10";
            Click(send);
            Assert.True(composer.IsRunning);
            window.Navigate("button");
            window.Navigate("agent");
            window.UpdateLayout();
            Assert.Same(composer, Part<AgentComposer>());
            Assert.False(composer.IsRunning);
            Assert.Equal("已停止", Part<SharedStateView>().Snapshot!.Values["状态"]);
            Assert.Equal("22 s", Part<SharedStateView>().Snapshot!.Values["采样间隔"]);
            Assert.Empty(Part<A2UiView>().GetVisualDescendants().OfType<Skeleton>());
            Assert.Equal(4, Part<A2UiView>().GetVisualDescendants().OfType<ReviewCard>().Count());
        }
        finally { window.Close(); }
    }

    [AvaloniaFact]
    public void NativeCardsReplaceSkeletonAndRetiredActionsAreInert()
    {
        var surface = A2UiSurface.CreateLocal();
        surface.Apply(Create);
        var renderer = new A2UiView { Surface = surface };
        var window = new Window { Classes = { "axis" }, Content = renderer, Width = 480, Height = 800 };
        var intents = new List<A2UiActionEventArgs>();
        renderer.ActionRequested += (_, action) => intents.Add(action);
        window.Show();
        try
        {
            Assert.NotEmpty(renderer.GetVisualDescendants().OfType<Skeleton>());
            Assert.Empty(renderer.GetVisualDescendants().OfType<Button>());
            surface.Apply(Update);
            window.UpdateLayout();
            var cards = renderer.GetVisualDescendants().OfType<ReviewCard>().ToArray();
            Assert.Equal(4, cards.Length);
            var edit = cards.OfType<ParameterPatchCard>().Single().GetVisualDescendants().OfType<TextBox>().Single();
            edit.Text = "6";
            Dispatcher.UIThread.RunJobs();
            var buttons = cards.Select(c => c.GetVisualDescendants().OfType<ActionButton>().Single()).ToArray();
            foreach (var button in buttons) button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(["inspectMetric", "reviewPatch", "inspectTrace", "focusEntity"], intents.Select(i => i.Name));
            Assert.Equal("6", intents[1].ProposedValue);
            Assert.Equal("abc", intents[2].Target);
            surface.Apply(Update);
            buttons[1].RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
            Assert.Equal(4, intents.Count);
        }
        finally { window.Close(); }
    }
}
