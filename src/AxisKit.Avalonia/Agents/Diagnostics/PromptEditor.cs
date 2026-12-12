using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Media;
using AxisKit.Avalonia.Controls;
using AxisKit.Avalonia.Forms;
using AxisKit.Core.Agents.Diagnostics;
using static AxisKit.Avalonia.Agents.AgentLayout;

namespace AxisKit.Avalonia.Agents;

public sealed class PromptEditor : UserControl
{
    public static readonly StyledProperty<PromptWorkspace?> WorkspaceProperty =
        AvaloniaProperty.Register<PromptEditor, PromptWorkspace?>(nameof(Workspace));
    public PromptWorkspace? Workspace { get => GetValue(WorkspaceProperty); set => SetValue(WorkspaceProperty, value); }
    public event EventHandler<string>? TestRequested;
    private readonly TextBox _template = new() { TextWrapping = TextWrapping.Wrap, AcceptsReturn = true,
        Height = 132, MaxLength = 16384, Watermark = "用 {{变量}} 插入参数" };
    private readonly StackPanel _variables = new() { Spacing = 8 };
    private readonly ComboBox _versions = new() { MinWidth = 92 };
    private readonly ActionButton _test = Action("试运行", ButtonKind.Primary, Glyph.Play);
    private readonly ActionButton _save = Action("保存版本", ButtonKind.Default, Glyph.Save);
    private readonly ActionButton _restore = Action("还原", ButtonKind.Text, Glyph.Reset);
    private readonly SelectableTextBlock _preview = new() { TextWrapping = TextWrapping.Wrap, LineHeight = 24 };
    private readonly TextBlock _feedback = Label("", true);
    private string? _rendered;
    public PromptEditor()
    {
        AutomationProperties.SetName(_template, "提示词模板");
        AutomationProperties.SetName(_versions, "已保存版本");
        Content = new StackPanel { Spacing = 14, Children = {
            Row("*,Auto,Auto,Auto", Label("提示词模板", strong: true), _versions, _restore, _save),
            Row("*,*", new StackPanel { Spacing = 12, Children = { _template, _variables } },
                Panel(new StackPanel { Spacing = 12, Children = { Label("展开预览", true),
                    new ScrollViewer { Content = _preview, Height = 202 } } })),
            Row("*,Auto", _feedback, _test) } };
        _template.TextChanged += (_, _) =>
        {
            if (Workspace == null || _template.Text == Workspace.Template) return;
            Workspace.Template = _template.Text ?? "";
            BuildVariables();
        };
        _save.Click += (_, _) => { Workspace?.Save(); Reload(); };
        _restore.Click += (_, _) =>
        {
            if (Workspace == null || _versions.SelectedIndex < 0) return;
            Workspace.Restore(_versions.SelectedIndex + 1);
            _template.Text = Workspace.Template;
            BuildVariables();
        };
        _test.Click += (_, _) => { if (_rendered != null) TestRequested?.Invoke(this, _rendered); };
        Reload();
    }
    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == WorkspaceProperty) Reload();
    }
    public void Reload()
    {
        _template.Text = Workspace?.Template ?? "";
        _template.IsEnabled = _save.IsEnabled = Workspace != null;
        _versions.ItemsSource = Workspace?.Versions.Select(v => $"版本 {v.Version}").ToArray();
        _versions.SelectedIndex = _versions.ItemCount - 1;
        _versions.IsEnabled = _restore.IsEnabled = _versions.ItemCount > 0;
        BuildVariables();
    }
    private void BuildVariables()
    {
        _variables.Children.Clear();
        if (Workspace is { } model)
        foreach (var key in model.Variables.Take(32))
        {
            var input = new Input { Text = model.Values.GetValueOrDefault(key), Placeholder = "输入变量值", MaxLength = 2048 };
            input.TextChanged += (_, _) =>
            {
                if (Workspace != model || !_variables.Children.Any(c => c is FormField f && f.Content == input)) return;
                model.Values[key] = input.Text ?? "";
                Preview();
            };
            _variables.Children.Add(new FormField { Label = key, LabelPlacement = FormLabelPlacement.Left, Content = input });
        }
        Preview();
    }
    private void Preview()
    {
        _rendered = null;
        try
        {
            var result = Workspace?.Render();
            _preview.Text = result?.Text;
            if (Workspace?.Variables.Skip(32).Any() == true) _feedback.Text = "最多编辑 32 个变量";
            else if (result == null || string.IsNullOrWhiteSpace(result.Text)) _feedback.Text = "请输入模板";
            else if (result.Unresolved.Length != 0) _feedback.Text = "缺少变量 · " + string.Join("、", result.Unresolved);
            else
            {
                _rendered = result.Text;
                _feedback.Text = $"已填入 {Workspace!.Variables.Count()} 个变量   ·   {_rendered.Length} 字符";
            }
        }
        catch (InvalidOperationException) { _preview.Text = ""; _feedback.Text = "展开结果超过长度限制"; }
        _test.IsEnabled = _rendered != null;
    }
}
