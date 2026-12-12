using System.Globalization;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using AxisKit.Avalonia.Agents;
using AxisKit.Avalonia.Controls;
using AxisKit.Avalonia.Scene;
using AxisKit.Core;
using AxisKit.Core.Agents;
using AxisKit.Core.Scene;

namespace Gallery;

public partial class CatalogView
{
    private Control IntelligenceDemo()
    {
        var frame = SceneSamples.Workshop();
        var targets = frame.GetTargets();
        var vehicle = targets.First(t => t.Kind == SceneObjectKind.Vehicle);
        var scene = new SceneViewport { Scene = frame, SelectedTarget = vehicle, Height = 225 };
        var viewport = new Border { CornerRadius = new CornerRadius(10), ClipToBounds = true, Child = scene };
        viewport.Bind(Border.BackgroundProperty, viewport.GetResourceObservable("AxisSubtle"));
        var composer = new AgentComposer
        {
            Entities = targets.Select(t => new AgentEntity(t.Id, t.Id)).ToArray(),
            Commands = ["对比耗时", "查看证据", "调整采样"],
            Text = "/调整采样 15"
        };
        var prompts = new SpatialPrompts();
        void Select(SceneTarget target)
        {
            var entity = new AgentEntity(target.Id, target.Id);
            scene.SelectedTarget = target;
            composer.Mention(entity);
            prompts.Items =
            [
                new("对比耗时", "/对比耗时 比较两次路线回放", entity),
                new("查看证据", "/查看证据 定位采样记录", entity),
                new("调整采样", "/调整采样 15", entity)
            ];
        }
        scene.TargetPicked += (_, pick) => { if (pick.Target != null) Select(pick.Target); };
        scene.TargetActivated += (_, pick) => Select(pick.Target);
        Select(vehicle);
        prompts.Invoked += (_, prompt) =>
        {
            if (prompt.Entity != null) composer.Mention(prompt.Entity);
            composer.Text = prompt.Text;
        };

        var journal = new TraceJournal(120);
        var trace = new TraceViewer { Journal = journal, Height = 300 };
        var chain = new ThoughtChain();
        var approval = new ToolApprovalCard();
        var state = new SharedStateView();
        var cards = new A2UiView();
        var note = Muted("");
        var policy = new Dictionary<string, ToolRisk>(StringComparer.Ordinal)
        {
            ["replay.sample"] = ToolRisk.Write, ["replay.inspect"] = ToolRisk.ReadOnly
        };
        var revision = 0;
        var interval = 30;
        var proposed = 15;
        var scope = vehicle.Id;
        string Interval() => interval.ToString(CultureInfo.InvariantCulture);
        void Log(string source, string title, string detail, string correlation, Tone tone = Tone.Info)
        {
            journal.Add(new(DateTimeOffset.Now, source, title, detail, tone, correlation));
            trace.Refresh();
        }
        void Snapshot(string phase) => state.Snapshot = new SharedStateSnapshot(
            new Dictionary<string, string> { ["对象"] = scope, ["采样间隔"] = $"{interval} s", ["状态"] = phase },
            state.Snapshot);
        void Progress(int count, string last)
        {
            var steps = new[] { $"读取快照 · {scope}", "核对两次回放", last };
            chain.Steps = steps.Select((name, i) => new PublicStep(name,
                i < count ? AgUiStatus.Completed : i == count ? AgUiStatus.Running : AgUiStatus.Idle,
                i < count ? TimeSpan.FromMilliseconds(180 + i * 210) : null)).ToArray();
        }
        void BeginCards()
        {
            var surface = A2UiSurface.CreateLocal();
            surface.Apply("""
                {"version":"1.0","createSurface":{"surfaceId":"review","catalogId":"urn:axiskit:catalog:review:1",
                "components":[{"id":"root","component":"Column","children":["rowA","rowB"]},
                {"id":"rowA","component":"Row","children":["metric","patch"]},
                {"id":"rowB","component":"Row","children":["proof","entity"]}]}}
                """);
            cards.Surface = surface;
        }
        void ShowEvidence()
        {
            cards.Surface!.Apply("""
                {"version":"1.0","updateComponents":{"surfaceId":"review","components":[
                {"id":"metric","component":"MetricDiffCard","title":"回放耗时","before":"84 s","after":"68 s","target":"sim_042"},
                {"id":"proof","component":"CitationCard","title":"回放记录 #042","target":"sim_042","excerpt":"相同起终点，第二条路线减少了 16 秒等待。"}]}}
                """);
        }
        void ShowActions(int? draft = null)
        {
            cards.Surface!.Apply($$$"""
                {"version":"1.0","updateComponents":{"surfaceId":"review","components":[
                {"id":"patch","component":"ParameterPatchCard","title":"采样间隔 · 秒","target":"interval","before":"{{{Interval()}}}","after":"{{{draft ?? (interval == 15 ? 30 : 15)}}}"},
                {"id":"entity","component":"EntityActionCard","title":"V-01","target":"V-01","summary":"已载入回放场景。定位对象后可以继续提问。"}]}}
                """);
        }

        void Review(int value)
        {
            proposed = value;
            approval.Review = new($"edit-{++revision}", "replay.sample", $"调整 {scope} 的本地回放参数。",
                [new("间隔", $"{interval} s", $"{proposed} s")], policy);
            Snapshot("待审批");
            Progress(3, "生成修订草案");
            note.Text = "请核对本次修改。只有允许后，本地回放参数才会更新。";
            Log("Review", "已生成修订草案", $"{scope} · {interval} s → {proposed} s", approval.Review.CallId);
        }
        void InspectTrace()
        {
            if (trace.SelectByCorrelation("sim_042")) trace.BringIntoView();
            else note.Text = "当前筛选条件下找不到引用记录，请清空日志筛选。";
        }
        approval.Decided += (_, decision) =>
        {
            var accepted = decision.Choice == AgentChoice.Approve;
            if (accepted) interval = proposed;
            note.Text = accepted ? $"已更新本地回放，每 {interval} 秒采样一次。" : $"已拒绝修订，仍每 {interval} 秒采样。";
            Snapshot(accepted ? "已应用" : "已拒绝");
            Progress(3, accepted ? "应用本地修订" : "保留原配置");
            Log("Decision", accepted ? "允许一次" : "拒绝本次修订", note.Text, decision.CallId, accepted ? Tone.Success : Tone.Warning);
            ShowActions();
        };
        cards.ActionRequested += (_, action) =>
        {
            switch (action.SourceComponentId, action.Name, action.Target)
            {
                case ("proof", "inspectTrace", "sim_042"):
                case ("metric", "inspectMetric", "sim_042"):
                    InspectTrace();
                    break;
                case ("entity", "focusEntity", "V-01"):
                    Select(vehicle);
                    scene.BringIntoView();
                    break;
                case ("patch", "reviewPatch", "interval"):
                    if (!int.TryParse(action.ProposedValue, NumberStyles.None, CultureInfo.InvariantCulture, out var value)
                        || value is < 1 or > 120 || value == interval)
                    {
                        Feedback.ShowMessage("请输入 1 至 120 之间且不同于当前值的整数", Tone.Warning);
                        return;
                    }
                    Review(value);
                    approval.BringIntoView();
                    break;
            }
        };

        var timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(650) };
        var phase = 0;
        var operation = "";
        var requested = 0;
        composer.Submitted += (_, request) =>
        {
            var tokens = request.Text.Split(' ', 2, StringSplitOptions.TrimEntries);
            operation = tokens[0];
            if (operation == "/调整采样" && (tokens.Length != 2 ||
                !int.TryParse(tokens[1], NumberStyles.None, CultureInfo.InvariantCulture, out requested) ||
                requested is < 1 or > 120 || requested == interval))
            {
                composer.IsRunning = false;
                composer.Text = request.Text;
                foreach (var entity in request.Entities) composer.Mention(entity);
                note.Text = $"请输入 /调整采样 加 1 至 120 之间的整数，当前间隔为 {interval} 秒。";
                return;
            }
            scope = request.Entities.Count == 0 ? scene.SelectedTarget?.Id ?? "全场景" :
                string.Join("、", request.Entities.Select(entity => entity.Label));
            phase = 0;
            approval.Review = null;
            note.Text = "正在检查本地回放快照，可随时停止。";
            Snapshot("分析中");
            Progress(0, "生成摘要");
            BeginCards();
            Log("Prompt", "收到本地指令", $"{scope} · {request.Text}", "prompt");
            timer.Start();
        };
        timer.Tick += (_, _) =>
        {
            if (!timer.IsEnabled) return;
            phase++;
            if (phase == 2) ShowEvidence();
            if (phase < 3) { Progress(phase, "生成摘要"); return; }
            timer.Stop();
            composer.IsRunning = false;
            ShowActions(operation == "/调整采样" ? requested : null);
            if (operation == "/调整采样") Review(requested);
            else
            {
                Progress(3, "生成对比摘要");
                Snapshot("已完成");
                approval.Review = new($"inspect-{++revision}", "replay.inspect", "只读查询，无参数写入。", [], policy);
                note.Text = "两次回放耗时分别为 84 秒与 68 秒。可查看证据或提交新的采样间隔。";
                Log("Summary", "本地对照完成", note.Text, "summary", Tone.Success);
                if (operation == "/查看证据") InspectTrace();
            }
        };
        void Stop(string reason)
        {
            timer.Stop();
            composer.IsRunning = false;
            Snapshot("已停止");
            note.Text = "演示已停止，回放参数保持原值。";
            chain.Steps = [new("已停止本地回放分析", AgUiStatus.Completed)];
            ShowEvidence();
            ShowActions();
            Log("Stop", reason, note.Text, "stop", Tone.Warning);
        }
        composer.StopRequested += (_, _) => Stop("用户停止");

        Log("Replay", "两次回放 · V-01", """{"run":42,"baselineSeconds":84,"candidateSeconds":68,"waitSavedSeconds":16}""",
            "sim_042", Tone.Success);
        Snapshot("已加载");
        Review(15);
        BeginCards();
        ShowEvidence();
        ShowActions();
        var left = Stack(false, viewport, Muted("点击对象加入上下文，或输入 @ 和 / 选择实体与指令。"), prompts, composer, note);
        var right = Stack(false, chain, approval, state);
        var columns = new Grid { ColumnSpacing = 16, RowSpacing = 12, Children = { left, right } };
        void Layout(bool narrow)
        {
            columns.ColumnDefinitions = new(narrow ? "*" : "1.15*,*");
            columns.RowDefinitions = new(narrow ? "Auto,Auto" : "Auto");
            Grid.SetColumn(right, narrow ? 0 : 1);
            Grid.SetRow(right, narrow ? 1 : 0);
        }
        Layout(false);
        columns.SizeChanged += (_, e) =>
        {
            if ((e.NewSize.Width < 670) != (columns.ColumnDefinitions.Count == 1)) Layout(e.NewSize.Width < 670);
        };
        var demo = Stack(false, Muted("本地演示   /   回放 #042   ·   所有变更仅保存在当前页面"), columns, cards, trace);
        // During detachment Avalonia is walking the old children. Stop work immediately,
        // then rebuild the cancelled view only if this cached tab is mounted again.
        var interrupted = false;
        demo.DetachedFromVisualTree += (_, _) =>
        {
            interrupted = timer.IsEnabled;
            timer.Stop();
        };
        demo.AttachedToVisualTree += (_, _) =>
        {
            if (!interrupted) return;
            interrupted = false;
            Stop("离开页面，停止演示");
        };
        return demo;
    }
}
