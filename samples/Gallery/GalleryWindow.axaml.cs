using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Styling;
using AxisKit.Core;
using AxisKit.Core.Agents;
using AxisKit.Core.Scene;

namespace Gallery;

public partial class GalleryWindow : Window
{
    private readonly TraceJournal _journal = new();
    private readonly A2UiSurface _surface = new();
    private AgUiRun _run = new();

    public GalleryWindow()
    {
        InitializeComponent();
        Latency.Values = [16, 24, 18, 27, 20, 26, 15, 12, 19, 27, 32, 12, 16, 21, 13, 11];
        ThemeButton.Click += (_, _) => Application.Current!.RequestedThemeVariant =
            ActualThemeVariant == ThemeVariant.Light ? ThemeVariant.Dark : ThemeVariant.Light;
        Plan.Click += (_, _) => Viewport.TopView();
        Fit.Click += (_, _) => Viewport.ResetView();
        Distance.ValueChanged += (_, _) => SetDistance();
        SetDistance();
        _surface.Apply("""
            {"version":"1.0","createSurface":{"surfaceId":"demo",
             "catalogId":"https://a2ui.org/specification/v1_0/catalogs/basic/catalog.json",
             "dataModel":{"label":"确认并完成"},"components":[
             {"id":"root","component":"Button","child":"label","variant":"primary","action":{"event":{"name":"advance"}}},
             {"id":"label","component":"Text","text":{"@path":"/label"}}]}}
            """);
        AgentView.Surface = _surface;
        AgentView.ActionRequested += (_, e) =>
        {
            if (e.Name == "advance")
                Advance();
        };
        Start();
        Viewer.Journal = _journal;
    }

    private void SetDistance()
    {
        Viewport.Scene = SceneSamples.Workshop(Distance.Value / 100);
        Percent.Text = $"{Distance.Value:F0}%";
    }

    private void Start()
    {
        _run = new AgUiRun();
        Apply("RUN_STARTED");
        Apply("STEP_STARTED", "加载场景");
        Apply("STEP_FINISHED", "加载场景");
        Apply("STEP_STARTED", "核对路线");
    }

    private void Advance()
    {
        if (_run.Status == AgUiStatus.Completed)
            Start();
        else
        {
            Apply("STEP_FINISHED", "核对路线");
            Apply("RUN_FINISHED");
        }
        var label = _run.Status == AgUiStatus.Completed ? "再运行一次" : "确认并完成";
        _surface.Apply(JsonSerializer.Serialize(new
        {
            version = "1.0",
            updateDataModel = new { surfaceId = "demo", path = "/label", value = label }
        }));
        Viewer.Refresh();
    }

    private void Apply(string type, string? name = null)
    {
        var json = JsonSerializer.Serialize(new { type, threadId = "gallery", runId = "demo", stepName = name });
        _run.Apply(json);
        var tone = type.EndsWith("FINISHED", StringComparison.Ordinal) ? Tone.Success : Tone.Info;
        _journal.Add(new(DateTimeOffset.Now, "AG-UI", $"{type}   {name}", json, tone, "demo"));
        Timeline.ItemsSource = _run.Steps.Select(s => s.Status == AgUiStatus.Completed
            ? new FlowStep(s.Name, "已完成", Tone.Success)
            : new FlowStep(s.Name, "进行中", Tone.Info)).ToList();
    }
}
