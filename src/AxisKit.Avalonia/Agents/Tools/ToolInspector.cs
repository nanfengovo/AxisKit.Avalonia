using System.Diagnostics;
using System.Text.Json;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.VisualTree;
using AxisKit.Avalonia.Controls;
using AxisKit.Avalonia.Feedback;
using AxisKit.Core.Agents.Tools;
using static AxisKit.Avalonia.Agents.AgentLayout;

namespace AxisKit.Avalonia.Agents;

/// <summary>Validate, confirm, then submit an immutable request through a trusted host callback.</summary>
public sealed class ToolInspector : UserControl
{
    public static readonly StyledProperty<ToolDefinition?> ToolProperty =
        AvaloniaProperty.Register<ToolInspector, ToolDefinition?>(nameof(Tool));
    public ToolDefinition? Tool { get => GetValue(ToolProperty); set => SetValue(ToolProperty, value); }
    public string ArgumentsJson { get => _arguments.Text ?? ""; set => _arguments.Text = value; }
    public string? Result => _response.Text;
    public PermissionPolicy Policy { get; } = new();
    public FeedbackHost? Host { get; set; }
    private Func<ToolRequest, CancellationToken, Task<string>>? _invoke;
    public Func<ToolRequest, CancellationToken, Task<string>>? InvokeAsync
    {
        get => _invoke;
        set
        {
            if (_invoke == value) return;
            Stop();
            Policy.RevokeAll();
            _invoke = value;
            Reset();
            UpdateState();
        }
    }
    private readonly StackPanel _body = new() { Spacing = 10 };
    private readonly TextBox _arguments = new() { Text = "{}", AcceptsReturn = true, TextWrapping = TextWrapping.Wrap, Height = 108, MaxLength = 65536 };
    private readonly SelectableTextBlock _response = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 16, 0) };
    private readonly TextBlock _status = Label("", true);
    private readonly ActionButton _run = Action("调试调用", ButtonKind.Primary, Glyph.Play);
    private readonly ActionButton _clear = Action("撤销会话授权", ButtonKind.Text);
    private readonly ActionButton _cancel = Action("停止", ButtonKind.Default, Glyph.Stop);
    private readonly ActionButton _check = Action("校验参数", ButtonKind.Default, Glyph.Check);
    private readonly Border _result = Panel(new ScrollViewer { MaxHeight = 178 });
    private readonly StackPanel _header = new();
    private readonly SelectableTextBlock _schema = new() { TextWrapping = TextWrapping.Wrap, Margin = new Thickness(0, 0, 16, 0) };
    private CancellationTokenSource? _active;

    public ToolInspector()
    {
        AutomationProperties.SetName(_arguments, "调用参数 JSON");
        AutomationProperties.SetLiveSetting(_status, AutomationLiveSetting.Polite);
        ((ScrollViewer)_result.Child!).Content = _response;
        _body.Children.Add(_header);
        var schemaPanel = new RevealPanel { IsExpanded = false, Child = Panel(new ScrollViewer { Content = _schema, MaxHeight = 180 }) };
        var schema = Action("输入 Schema", ButtonKind.Text, Glyph.Code);
        schema.Click += (_, _) =>
        {
            schemaPanel.IsExpanded = !schemaPanel.IsExpanded;
            schema.Content = schemaPanel.IsExpanded ? "收起 Schema" : "输入 Schema";
        };
        _body.Children.Add(Row("*,Auto", Label("调用参数 · JSON", true), schema));
        _body.Children.Add(schemaPanel);
        _body.Children.Add(_arguments);
        _body.Children.Add(Row("*,Auto,Auto,Auto", _status, _clear, _check,
            new StackPanel { Children = { _run, _cancel } }));
        _body.Children.Add(_result);
        Content = _body;
        _check.Click += (_, _) =>
        {
            if (ValidateRequest() != null) _status.Text = "参数校验通过";
        };
        _arguments.TextChanged += (_, _) => { if (_active == null) Reset(); };
        _run.Click += async (_, _) => await RunAsync();
        _cancel.Click += (_, _) => Stop();
        _clear.Click += (_, _) => { Policy.RevokeAll(); _clear.IsVisible = false; _status.Text = "会话授权已撤销"; };
        DetachedFromVisualTree += (_, _) => { Stop(); Policy.RevokeAll(); _clear.IsVisible = false; };
        UpdateState();
        Reset();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != ToolProperty) return;
        Stop();
        Policy.RevokeAll();
        _header.Children.Clear();
        if (Tool is { } tool)
            _header.Children.Add(Row("Auto,*,Auto", new LineIcon { NameKey = Glyph.Settings },
                Label($"{tool.Source}   /   {tool.Name}", strong: true), PermissionDialog.RiskBadge(tool.Risk)));
        _schema.Text = Tool?.InputSchema;
        Reset();
        UpdateState();
    }

    private void Reset()
    {
        _result.IsVisible = false;
        _response.Text = null;
        _status.Text = Tool == null ? "请选择工具" : "执行前核对参数与授权";
    }

    private ToolRequest? ValidateRequest()
    {
        if (Tool == null) return null;
        try { return new ToolRequest(Tool, ArgumentsJson); }
        catch (JsonException e) { _status.Text = e.LineNumber == null ? e.Message : "请检查 JSON 格式"; }
        catch (ArgumentException) { _status.Text = "工具定义无效"; }
        return null;
    }

    private void Stop()
    {
        if (_active == null) return;
        var pending = _active;
        _active = null;
        try { pending.Cancel(); }
        catch (AggregateException) { /* Keep host details private. */ }
        _status.Text = "已停止等待结果";
        UpdateState();
    }

    private void UpdateState()
    {
        var running = _active != null;
        _cancel.IsVisible = running;
        _run.IsVisible = !running;
        _arguments.IsReadOnly = running;
        _clear.IsVisible = Policy.Count > 0 && !running;
        _check.IsEnabled = _run.IsEnabled = Tool != null && !running;
    }

    private async Task RunAsync()
    {
        if (_active != null || !this.IsAttachedToVisualTree()) return;
        Reset();
        if (ValidateRequest() is not { } request) return;
        var layer = Host ?? this.FindAncestorOfType<FeedbackHost>();
        if (layer == null || InvokeAsync is not { } invoke) { _status.Text = "需要宿主提供授权层和调用接口"; return; }
        using var source = new CancellationTokenSource();
        _active = source;
        UpdateState();
        try
        {
            var allowed = await PermissionDialog.ShowAsync(layer, request, Policy, source.Token);
            if (_active != source) return;
            if (!allowed) { _status.Text = "未授权，未调用"; return; }
            if (request.ArgumentsJson != ArgumentsJson || invoke != InvokeAsync)
            {
                _status.Text = "参数或宿主已变更，请重新核对";
                return;
            }
            _status.Text = "正在等待宿主返回…";
            var timer = Stopwatch.StartNew();
            var response = await invoke(request, source.Token).WaitAsync(source.Token);
            if (_active != source) return;
            if (request.ArgumentsJson != ArgumentsJson || invoke != InvokeAsync)
            {
                _status.Text = "参数或宿主已变更，已忽略旧结果";
                return;
            }
            _response.Text = response;
            _result.IsVisible = true;
            _status.Text = $"收到结果 · {timer.Elapsed.TotalMilliseconds:F0} ms";
        }
        catch (Exception) { if (_active == source) _status.Text = "调用未完成，请检查宿主状态"; }
        finally { if (_active == source) { _active = null; UpdateState(); } }
    }
}
