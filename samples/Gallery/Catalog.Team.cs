using Avalonia;
using Avalonia.Controls;
using AxisKit.Avalonia.Agents;
using AxisKit.Core;
using AxisKit.Core.Agents.Collaboration;

namespace Gallery;

public partial class CatalogView
{
    private void Team()
    {
        var profiles = new[]
        {
            AgentProfile.FromCard("route", """
                {"name":"路线规划助手","version":"1.4","description":"检查候选路线，生成交接说明。","skills":[
                {"id":"route-check","name":"路线复核","description":"核对检查点与通行条件。"},
                {"id":"brief","name":"交接摘要","description":"整理本次检查结果。"}]}
                """, AgentAvailability.Available),
            AgentProfile.FromCard("evidence", """
                {"name":"记录助手","version":"2.1","description":"在样例记录中查找对应证据。","skills":[
                {"id":"audit","name":"证据检索","description":"定位事件与时间范围。"}]}
                """, AgentAvailability.Busy),
            AgentProfile.FromCard("planner", """
                {"name":"排程助手","version":"1.0","description":"评估等待时间。","skills":[
                {"id":"plan","name":"重新排程","description":"对比时间窗口。"}]}
                """, AgentAvailability.Offline)
        };
        var picker = new AgentSelector { Agents = profiles, SelectedAgent = profiles[0] };
        var card = new AgentCard();
        card.Bind(AgentCard.ProfileProperty, picker.GetObservable(AgentSelector.SelectedAgentProperty));
        var log = new DelegationLog();
        log.Apply(new("T-01", null, "studio", "核对建议路线", DelegationState.Working, "等待协作助手完成复核。", TimeSpan.FromSeconds(3.2)));
        log.Apply(new("T-02", "T-01", "evidence", "汇总两次回放", DelegationState.Completed, "已生成耗时对比。", TimeSpan.FromSeconds(1.7)));
        log.Apply(new("T-03", "T-01", "route", "确认检查范围", DelegationState.InputRequired, "补充样例范围 B-02 至 B-03 后可完成复核。", TimeSpan.FromSeconds(0.8)));
        var timeline = new DelegationTimeline { Log = log, SelectedTask = log.Items[^1] };
        var viewer = new ArtifactViewer();
        var reports = new Dictionary<string, ArtifactHistory>();
        ArtifactHistory Report(string id) => new([
            new("v1", "review.txt", "text/plain", "路线复核\n\n预计耗时 42 秒\n待确认检查范围", id),
            new("v2", "review.txt", "text/plain", "路线复核\n\n预计耗时 27 秒\n检查点 B-02 → B-03\n预计节省 15 秒", id)]);
        reports["T-02"] = Report("T-02");
        void ShowReport()
        {
            var id = timeline.SelectedTask?.Id;
            viewer.History = id != null ? reports.GetValueOrDefault(id) : null;
        }
        timeline.PropertyChanged += (_, e) => { if (e.Property == DelegationTimeline.SelectedTaskProperty) ShowReport(); };
        timeline.SelectedTask = log.Items[1];
        viewer.ComparePrevious = true;
        card.DelegationRequested += (_, skill) =>
        {
            var task = new DelegatedTask($"T-{log.Items.Count + 1:00}", "T-01", skill.Source, skill.Title,
                DelegationState.InputRequired, "补充样例范围 B-02 至 B-03 后生成报告。", TimeSpan.Zero);
            log.Apply(task);
            timeline.SelectedTask = task;
            Feedback.ShowMessage("已委派给 " + skill.Source + "，请在下方补充信息", Tone.Success);
        };
        timeline.CancelRequested += (_, t) =>
        {
            if (t.ParentId == null) { Feedback.ShowMessage("主流程由本地示例管理", Tone.Info); return; }
            log.Apply(t with { State = DelegationState.Cancelled, Detail = "模拟助手已确认取消。" });
        };
        timeline.InputRequested += (_, t) =>
        {
            reports[t.Id] = Report(t.Id);
            log.Apply(t with { State = DelegationState.Completed, Detail = "已复核 B-02 至 B-03。", Elapsed = t.Elapsed.Add(TimeSpan.FromSeconds(1.2)) });
            ShowReport();
        };
        Example("选择协作助手", Pair(picker, card), """
            var profile = AgentProfile.FromCard(source, json, AgentAvailability.Available);
            var card = new AgentCard { Profile = profile };
            card.DelegationRequested += (_, skill) => RequestDelegation(skill);
            """);
        Example("任务与产出物", Pair(timeline, viewer), """
            var timeline = new DelegationTimeline { Log = log };
            var viewer = new ArtifactViewer { History = history, ComparePrevious = true };
            """);
    }
}
