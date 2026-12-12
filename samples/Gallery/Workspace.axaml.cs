using System.Text.Json;
using Avalonia.Controls;
using AxisKit.Avalonia.Scene;
using AxisKit.Core;
using AxisKit.Core.Agents;
using AxisKit.Core.Scene;

namespace Gallery;

/// <summary>Offline composition. A proposed object, a human pick and a local review are separate facts.</summary>
public partial class Workspace : UserControl
{
    private static readonly JsonSerializerOptions EventJson = new()
    {
        Encoder = System.Text.Encodings.Web.JavaScriptEncoder.Create(System.Text.Unicode.UnicodeRanges.All)
    };
    private static readonly SceneTarget Candidate = new(SceneObjectKind.Vehicle, "V-01");
    private readonly TraceJournal _journal = new();
    private readonly A2UiSurface _surface = new();
    private AgUiRun _run = new();
    private int _iteration;
    private bool _cancelled;
    private bool Ended => _cancelled || _run.Status == AgUiStatus.Completed;
    private bool Available => !Ended && Viewport.SuggestedTarget == Candidate
        && Viewport.Scene?.GetTargets().Contains(Candidate) == true;
    private bool Matches => Available && Viewport.SelectedTarget == Candidate;

    public Workspace()
    {
        InitializeComponent();
        Plan.Click += (_, _) => Viewport.TopView();
        Fit.Click += (_, _) => Viewport.ResetView();
        Distance.ValueChanged += (_, _) => SetDistance();
        SetDistance();
        Viewer.Journal = _journal;
        _surface.Apply("""
            {"version":"1.0","createSurface":{"surfaceId":"review",
             "catalogId":"https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json",
             "components":[
             {"id":"root","component":"Button","child":"label","action":{"event":{"name":"select"}}},
             {"id":"label","component":"Text","text":"选中建议"}]}}
            """);
        AgentView.Surface = _surface;
        AgentView.ActionRequested += (_, e) =>
        {
            if (e is not { SurfaceId: "review", SourceComponentId: "root", Name: "select" } || !Available || Matches)
                return;
            Viewport.SelectedTarget = Candidate;
            Pick(Candidate);
        };
        Confirm.Click += (_, _) => ConfirmReview();
        Restart.Click += (_, _) => { if (Ended) Start(); };
        Viewport.PropertyChanged += (_, e) =>
        {
            if (!Ended && _run.Status == AgUiStatus.Running &&
                (e.Property == SceneViewport.SelectedTargetProperty || e.Property == SceneViewport.SuggestedTargetProperty ||
                 e.Property == SceneViewport.SceneProperty && (Matches != Confirm.IsEnabled || Available != (AgentView.IsEnabled || Confirm.IsEnabled))))
                RefreshReview();
        };
        Cancel.Click += (_, _) =>
        {
            if (Ended) return;
            _cancelled = true;
            Trace("用户", "取消本地核对", "未提交决定，已停止本地回放。", Tone.Warning);
            RefreshReview();
        };
        Viewport.TargetPicked += (_, e) => Pick(e.Target);
        Start();
    }

    private void SetDistance()
    {
        Viewport.Scene = SceneSamples.Workshop(Distance.Value / 100);
        Percent.Text = $"{Distance.Value:F0}%";
        DistanceStat.Value = $"{Distance.Value:F0}";
        Count.Value = Viewport.Scene.GetTargets().Count.ToString();
    }

    private void Start()
    {
        _iteration++;
        _cancelled = false;
        Viewport.SelectedTarget = null;
        Viewport.SuggestedTarget = Candidate;
        _run = new AgUiRun();
        Apply("RUN_STARTED", "开始场景核对");
        foreach (var step in new[] { "读取场景", "定位 V-01" })
        {
            Apply("STEP_STARTED", step);
            Apply("STEP_FINISHED", step);
        }
        Apply("STEP_STARTED", "人工核对");
        RefreshReview();
    }

    private void Pick(SceneTarget? target)
    {
        Trace("用户", target == null ? "清空选择" : $"选中 {target.Id}", target?.Id ?? "未选择", Tone.Info);
        RefreshReview();
    }

    private void ConfirmReview()
    {
        // A declarative surface can suggest a pick. Only this separate host control may commit.
        if (!Matches) return;
        Trace("用户", "确认对象 V-01", "仅记录本地核对结果。", Tone.Success);
        Apply("STEP_FINISHED", "人工核对");
        Apply("RUN_FINISHED", "核对结束");
        RefreshReview();
    }

    private void RefreshReview()
    {
        var done = _run.Status == AgUiStatus.Completed;
        string status = _cancelled ? "已取消" : done ? "已核对" : Matches ? "待确认" : "待核对";
        State.Content = StepStat.Description = status;
        State.Tone = _cancelled ? Tone.Neutral : done ? Tone.Success : Tone.Warning;
        StepStat.Value = _run.Steps.Count(s => s.Status == AgUiStatus.Completed).ToString();
        Timeline.ItemsSource = _run.Steps.Select(s => s.Status == AgUiStatus.Completed
            ? new FlowStep(s.Name, "完成", Tone.Success) : new FlowStep(s.Name, status, State.Tone)).ToList();
        if (Ended) Viewport.SuggestedTarget = null;
        Current.Text = Ended ? status : "建议 V-01";
        Hint.Text = _cancelled ? "未确认，可重新核对。" : done ? "已核对 V-01，未执行外部操作。"
            : !Available ? "建议对象已失效，请取消本次核对。"
            : Matches ? "已选 V-01，对象一致。" : Viewport.SelectedTarget == null
            ? "未选择。请在场景中点选车辆。" : $"已选 {Viewport.SelectedTarget.Id}，对象不一致。";
        AgentView.IsEnabled = Available && !Matches;
        AgentView.IsVisible = !Ended;
        Confirm.IsEnabled = Matches;
        Origin.IsVisible = Cancel.IsVisible = !Ended;
        Restart.IsVisible = Ended;
    }

    private void Apply(string type, string description)
    {
        var stepName = type.StartsWith("STEP_", StringComparison.Ordinal) ? description : null;
        var payload = new System.Text.Json.Nodes.JsonObject
        {
            ["type"] = type, ["threadId"] = "gallery", ["runId"] = $"demo-{_iteration}"
        };
        if (stepName != null) payload["stepName"] = stepName;
        var json = payload.ToJsonString(EventJson);
        _run.Apply(json);
        var finished = type.EndsWith("FINISHED", StringComparison.Ordinal);
        var summary = stepName == null ? description : $"{description} · {(finished ? "完成" : "开始")}";
        Trace("AG-UI", summary, json, finished ? Tone.Success : Tone.Info);
    }

    private void Trace(string source, string summary, string detail, Tone tone)
    {
        _journal.Add(new(DateTimeOffset.Now, source, summary, detail, tone, _run.RunId ?? ""));
        Events.Value = _journal.Snapshot().Count.ToString();
        Viewer.Refresh();
    }
}
