using System.Text;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Platform.Storage;
using AxisKit.Avalonia.Controls;
using AxisKit.Core.Agents.Collaboration;
using static AxisKit.Avalonia.Agents.AgentLayout;

namespace AxisKit.Avalonia.Agents;

/// <summary>Plain text preview and adjacent-revision diff. A host can supply a save handler for sandboxed platforms.</summary>
public sealed class ArtifactViewer : UserControl
{
    public static readonly StyledProperty<ArtifactHistory?> HistoryProperty =
        AvaloniaProperty.Register<ArtifactViewer, ArtifactHistory?>(nameof(History));
    public ArtifactHistory? History { get => GetValue(HistoryProperty); set => SetValue(HistoryProperty, value); }
    public Func<ArtifactRevision, Task>? SaveAsync { get; set; }
    public int RevisionIndex { get => _versions.SelectedIndex; set => _versions.SelectedIndex = value; }
    public bool ComparePrevious { get => _compare.IsChecked == true; set => _compare.IsChecked = value; }
    private readonly ComboBox _versions = new() { MinWidth = 84 };
    private readonly CheckBox _compare = new() { Content = "对比上一版" };
    private readonly ActionButton _save = Action("导出", ButtonKind.Text, Glyph.Download);
    private readonly ActionButton _copy = Action("复制", ButtonKind.Text, Glyph.Copy);
    private readonly TextBlock _info = Label("", true);
    private readonly SelectableTextBlock _preview = new() { TextWrapping = TextWrapping.Wrap, LineHeight = 22 };
    private readonly ScrollViewer _scroll;
    private ArtifactRevision? Current => History is { } h && (uint)RevisionIndex < h.Revisions.Length ? h.Revisions[RevisionIndex] : null;

    public ArtifactViewer()
    {
        _scroll = new ScrollViewer { Content = _preview, MaxHeight = 288, MinHeight = 124, Padding = new Thickness(12) };
        _scroll.Bind(BackgroundProperty, _scroll.GetResourceObservable("AxisSubtle"));
        Content = new StackPanel { Spacing = 10, Children = {
            new WrapPanel { Children = { _versions, _compare, _copy, _save } }, _info, _scroll } };
        _compare.Margin = new Thickness(8, 0);
        _versions.SelectionChanged += (_, _) => Refresh();
        _compare.IsCheckedChanged += (_, _) => Refresh();
        _copy.Click += async (_, _) =>
        {
            if (TopLevel.GetTopLevel(this)?.Clipboard is not { } clipboard) { _info.Text = "剪贴板不可用"; return; }
            try { await clipboard.SetTextAsync(_preview.Text); _info.Text = "已复制当前预览"; }
            catch (Exception) { _info.Text = "复制失败"; }
        };
        _save.Click += async (_, _) =>
        {
            if (Current is not { } file || _save.IsBusy) return;
            _save.IsBusy = true;
            try
            {
                if (SaveAsync is { } save) await save(file);
                else if (TopLevel.GetTopLevel(this)?.StorageProvider is { CanSave: true } storage)
                {
                    var name = Path.GetFileName(file.FileName.Replace('\\', '/'));
                    var target = await storage.SaveFilePickerAsync(new FilePickerSaveOptions { SuggestedFileName = name });
                    if (target == null) return;
                    using (target)
                    {
                        await using var stream = await target.OpenWriteAsync();
                        if (stream.CanSeek) stream.SetLength(0);
                        await stream.WriteAsync(Encoding.UTF8.GetBytes(file.Text));
                    }
                }
                else { _info.Text = "此环境不支持保存，请复制内容"; return; }
                if (file == Current) _info.Text = "已导出 " + file.Id;
            }
            catch (Exception) { if (file == Current) _info.Text = "导出失败，请检查写入权限"; }
            finally { _save.IsBusy = false; }
        };
        Refresh();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property != HistoryProperty) return;
        _versions.ItemsSource = History?.Revisions.Select(r => r.Id).ToArray();
        RevisionIndex = (History?.Revisions.Length ?? 0) - 1;
        Refresh();
    }

    private void Refresh()
    {
        _compare.IsEnabled = RevisionIndex > 0;
        if (!_compare.IsEnabled) ComparePrevious = false;
        _copy.IsEnabled = _save.IsEnabled = Current != null;
        _scroll.ScrollToHome();
        if (Current is not { } file) { _info.Text = "暂无产出物"; _preview.Text = ""; return; }
        _info.Text = $"{file.FileName}  ·  {file.MediaType}  ·  {file.TaskId}";
        if (!ComparePrevious) { _preview.Text = file.Text; return; }
        var changes = ArtifactHistory.Compare(History!.Revisions[RevisionIndex - 1].Text, file.Text);
        var display = new StringBuilder();
        int added = 0, removed = 0;
        foreach (var line in changes)
        {
            if (line.Kind == EditKind.Insert) added++;
            if (line.Kind == EditKind.Remove) removed++;
            display.Append(line.Kind switch { EditKind.Insert => "+ ", EditKind.Remove => "− ", _ => "  " }).AppendLine(line.Text);
        }
        _info.Text += $"   +{added}  −{removed}";
        _preview.Text = display.ToString();
    }
}
