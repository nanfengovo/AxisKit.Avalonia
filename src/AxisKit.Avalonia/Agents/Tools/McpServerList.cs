using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.VisualTree;
using AxisKit.Avalonia.Controls;
using AxisKit.Avalonia.Feedback;
using AxisKit.Avalonia.Forms;
using AxisKit.Core;
using AxisKit.Core.Agents.Tools;
using static AxisKit.Avalonia.Agents.AgentLayout;

namespace AxisKit.Avalonia.Agents;

/// <summary>Edits connection metadata, delegating actual, approved probes to the host.</summary>
public sealed class McpServerList : UserControl
{
    public static readonly StyledProperty<McpRegistry?> ServersProperty =
        AvaloniaProperty.Register<McpServerList, McpRegistry?>(nameof(Servers));
    public McpRegistry? Servers { get => GetValue(ServersProperty); set => SetValue(ServersProperty, value); }
    public FeedbackHost? Host { get; set; }
    private Func<McpServer, CancellationToken, Task<int>>? _probe;
    public Func<McpServer, CancellationToken, Task<int>>? ProbeAsync
    {
        get => _probe;
        set { _probe = value; Refresh(); }
    }

    private readonly StackPanel _rows = new() { Spacing = 7 };
    private readonly ActionButton _add = Action("添加服务", ButtonKind.Primary, Glyph.Plus);
    private readonly TextBlock _summary = Label("", true);
    private CancellationTokenSource? _lifetime;
    private FeedbackHost? Layer => Host ?? this.FindAncestorOfType<FeedbackHost>();

    public McpServerList()
    {
        Content = new StackPanel { Spacing = 10, Children = { Row("*,Auto", _summary, _add), _rows } };
        _add.Click += async (_, _) => await Edit(null);
        AttachedToVisualTree += (_, _) =>
        {
            _lifetime = new();
            if (Servers != null) Servers.Changed += OnChanged;
            Refresh();
        };
        DetachedFromVisualTree += (_, _) =>
        {
            if (Servers != null) Servers.Changed -= OnChanged;
            try { _lifetime?.Cancel(); }
            catch (AggregateException) { /* Do not leak host callback errors on page close. */ }
            _lifetime?.Dispose();
            _lifetime = null;
        };
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != ServersProperty) return;
        if (change.GetOldValue<McpRegistry?>() is { } old) old.Changed -= OnChanged;
        if (Servers != null && this.IsAttachedToVisualTree()) Servers.Changed += OnChanged;
        Refresh();
    }

    private void OnChanged(object? sender, EventArgs args) => Refresh();

    private async Task Edit(McpServer? server)
    {
        if (Layer is not { IsPromptOpen: false } host || Servers is not { } registry || _lifetime == null) return;
        var name = new Input { Text = server?.Name, Placeholder = "本地服务标识", MaxLength = 64 };
        var target = new Input { Text = server?.Target, Placeholder = "HTTPS 地址或本地程序别名", MaxLength = 2048 };
        var transport = new Segmented { ItemsSource = new[] { "Streamable HTTP", "stdio" },
            SelectedIndex = server?.Transport == McpTransport.Stdio ? 1 : 0 };
        var body = new StackPanel { Spacing = 14, Children =
        {
            new FormField { Label = "名称", Content = name, IsRequired = true },
            new FormField { Label = "传输方式", Content = transport },
            new FormField { Label = "连接目标", Content = target, IsRequired = true, Help = "凭据请在宿主配置，此处仅保存连接信息。" }
        }};
        if (!await host.ShowDialogAsync(server == null ? "添加 MCP 服务" : "编辑 MCP 服务", body, "保存", "取消", _lifetime.Token)
            || Servers != registry || !this.IsAttachedToVisualTree()) return;
        try
        {
            registry.Save(new(name.Text?.Trim() ?? "", transport.SelectedIndex == 0 ? McpTransport.StreamableHttp : McpTransport.Stdio,
                target.Text?.Trim() ?? ""), server?.Name);
        }
        catch (ArgumentException error) { host.ShowMessage(error.Message, Tone.Warning); }
    }

    private void Refresh()
    {
        var entries = Servers?.Entries;
        _rows.Children.Clear();
        _summary.Text = $"共 {entries?.Count ?? 0} 个服务    ·    可用 {entries?.Count(e => e.Health == McpHealth.Ready) ?? 0} 个";
        _add.IsEnabled = Servers != null && Layer != null;
        if (entries == null) return;
        foreach (var entry in entries)
        {
            var server = entry.Server;
            var busy = entry.Health == McpHealth.Checking;
            var probe = Action("检测", ButtonKind.Default, Glyph.Pulse);
            probe.IsBusy = busy;
            probe.IsEnabled = _probe != null;
            probe.Click += async (_, _) =>
            {
                if (Servers is not { } registry || _probe == null || _lifetime == null || !probe.IsAttachedToVisualTree()) return;
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(_lifetime.Token);
                timeout.CancelAfter(TimeSpan.FromSeconds(15));
                await registry.ProbeAsync(server.Name, _probe, timeout.Token);
                if (timeout.IsCancellationRequested && this.IsAttachedToVisualTree())
                    Layer?.ShowMessage("检测超时，已保留上次结果", Tone.Warning);
            };
            var edit = Action("编辑", ButtonKind.Text);
            edit.IsEnabled = !busy && Layer != null;
            edit.Click += async (_, _) => await Edit(server);
            var remove = Action("", ButtonKind.Text, Glyph.Close);
            remove.Classes.Add("icon-only");
            remove.IsEnabled = edit.IsEnabled;
            ToolTip.SetTip(remove, "移除服务");
            AutomationProperties.SetName(remove, $"移除 {server.Name}");
            remove.Click += async (_, _) =>
            {
                if (Layer is not { IsPromptOpen: false } host || Servers is not { } registry || _lifetime == null) return;
                if (await host.ShowDialogAsync("移除服务", $"移除 {server.Name} 的本地配置？", "移除", "取消", _lifetime.Token)
                    && registry == Servers && registry.Entries.Contains(entry))
                    registry.Remove(server.Name);
            };
            var (caption, tone) = entry.Health switch
            {
                McpHealth.Ready => ($"{entry.ToolCount} 个工具 · {entry.Elapsed?.TotalMilliseconds:F0} ms", Tone.Success),
                McpHealth.Failed => ("检测失败", Tone.Error),
                McpHealth.Checking => ("检测中", Tone.Warning),
                _ => ("未检测", Tone.Neutral)
            };
            var endpoint = Label((server.Transport == McpTransport.Stdio ? "stdio" : "HTTP") + "   ·   " + server.Target, true);
            endpoint.MaxLines = 1;
            endpoint.TextTrimming = TextTrimming.CharacterEllipsis;
            ToolTip.SetTip(endpoint, server.Target);
            var title = new StackPanel { Spacing = 3, Children = { Label(server.Name, strong: true), endpoint } };
            var glyph = new LineIcon { NameKey = Glyph.Layers, Width = 17, Height = 17 };
            glyph.Bind(LineIcon.ForegroundProperty, glyph.GetResourceObservable("AxisMuted"));
            _rows.Children.Add(Panel(Row("20,*,Auto,Auto,Auto,Auto", glyph, title, new StatusBadge
                { Content = caption, Tone = tone, VerticalAlignment = VerticalAlignment.Center }, probe, edit, remove)));
        }
    }
}
