using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform.Storage;
using AxisKit.Avalonia.Controls;
using AxisKit.Core.Agents.Messaging;

namespace AxisKit.Avalonia.Agents;

/// <summary>Bounded local drafts. Hosts supply the explicit upload callback and own receipts.</summary>
public sealed class AttachmentPicker : UserControl
{
    public const int Capacity = 5;
    public Func<MessageAttachment, IProgress<int>, CancellationToken, Task<string>>? UploadAsync { get; init; }
    public IReadOnlyList<MessageAttachment> Attachments => _items.AsReadOnly();
    public event EventHandler? Changed;
    private readonly List<MessageAttachment> _items = [];
    private readonly StackPanel _rows = new() { Spacing = 5 };
    private readonly TextBlock _hint = AgentLayout.Label("可拖入文件 · 每个不超过 5 MB", true);
    private readonly ActionButton _open = AgentLayout.Action("添加附件", ButtonKind.Default, Glyph.Plus);
    private int _version;

    public AttachmentPicker()
    {
        Content = new StackPanel { Spacing = 8, Children = { AgentLayout.Row("Auto,*", _open, _hint), _rows } };
        _open.Click += async (_, _) =>
        {
            var version = _version;
            try
            {
                var provider = TopLevel.GetTopLevel(this)?.StorageProvider;
                if (provider?.CanOpen != true) { _hint.Text = "此平台不支持文件选择"; return; }
                var files = await provider.OpenFilePickerAsync(new FilePickerOpenOptions { AllowMultiple = true });
                if (version == _version) await ReadFiles(files);
            }
            catch (Exception) { _hint.Text = "无法打开文件选择器"; }
        };
        DragDrop.SetAllowDrop(this, true);
        AddHandler(DragDrop.DragOverEvent, (_, e) =>
        {
            e.DragEffects = e.DataTransfer.Contains(DataFormat.File) ? DragDropEffects.Copy : DragDropEffects.None;
            e.Handled = true;
        });
        AddHandler(DragDrop.DropEvent, async (_, e) =>
        {
            e.Handled = true;
            try { await ReadFiles(e.DataTransfer.TryGetFiles()?.OfType<IStorageFile>() ?? []); }
            catch (Exception) { _hint.Text = "无法读取拖入的文件"; }
        });
        DetachedFromVisualTree += (_, _) =>
        {
            _version++;
            foreach (var item in _items.ToArray()) item.Cancel();
        };
    }

    private async Task ReadFiles(IEnumerable<IStorageFile> files)
    {
        var version = _version;
        foreach (var file in files)
        {
            if (version != _version) break;
            if (_items.Count == Capacity) { _hint.Text = "最多添加 5 个附件"; break; }
            try
            {
                await using var stream = await file.OpenReadAsync();
                var attachment = await MessageAttachment.ReadAsync(file.Name, stream);
                if (version == _version) Add(attachment);
            }
            catch (Exception) { _hint.Text = "附件为空、超过 5 MB 或无法读取"; }
        }
    }

    public void Add(MessageAttachment attachment)
    {
        ArgumentNullException.ThrowIfNull(attachment);
        if (_items.Count == Capacity) throw new InvalidOperationException("Too many attachments.");
        if (_items.Contains(attachment)) return;
        _items.Add(attachment);
        var label = AgentLayout.Label(attachment.Name);
        label.MaxLines = 1;
        label.TextTrimming = TextTrimming.CharacterEllipsis;
        var status = AgentLayout.Label("", true);
        var transfer = AgentLayout.Action("", ButtonKind.Subtle);
        transfer.IsVisible = UploadAsync != null;
        var remove = AgentLayout.Action("移除", ButtonKind.Text);
        var preview = new Image { Width = 40, Height = 40, Stretch = Stretch.Uniform, IsVisible = false };
        if (attachment.CanPreviewPng())
        {
            try
            {
                using var data = new MemoryStream(attachment.Content.ToArray());
                preview.Source = new Bitmap(data);
                preview.IsVisible = true;
            }
            catch (Exception) { /* Malformed images remain file-only attachments. */ }
        }
        var row = AgentLayout.Row("Auto,*,Auto,Auto", preview,
            new StackPanel { Spacing = 2, Children = { label, status } }, transfer, remove);
        void Refresh(object? sender, EventArgs e)
        {
            var state = attachment.State switch
            {
                AttachmentState.Ready => "待上传", AttachmentState.Uploaded => "已上传",
                AttachmentState.Uploading => $"上传中 {attachment.Percent}%",
                AttachmentState.Failed => "上传失败", _ => "已取消"
            };
            status.Text = $"{Math.Ceiling(attachment.Content.Length / 1024d)} KB · {state}";
            transfer.Content = attachment.State == AttachmentState.Uploading ? "取消" : "上传";
            transfer.IsVisible = UploadAsync != null && attachment.State != AttachmentState.Uploaded;
            Changed?.Invoke(this, EventArgs.Empty);
        }
        transfer.Click += async (_, _) =>
        {
            if (attachment.State == AttachmentState.Uploading) attachment.Cancel();
            else if (UploadAsync != null) await attachment.TransferAsync(UploadAsync);
        };
        remove.Click += (_, _) =>
        {
            if (!_items.Contains(attachment)) return;
            Remove(attachment);
        };
        attachment.Changed += Refresh;
        _release[attachment] = () =>
        {
            attachment.Changed -= Refresh;
            _rows.Children.Remove(row);
            (preview.Source as Bitmap)?.Dispose();
            preview.Source = null;
        };
        _rows.Children.Add(row);
        UpdateHint();
        Refresh(this, EventArgs.Empty);
    }

    private readonly Dictionary<MessageAttachment, Action> _release = [];

    public void Remove(MessageAttachment attachment)
    {
        if (!_items.Remove(attachment)) return;
        _release[attachment]();
        _release.Remove(attachment);
        attachment.Cancel();
        UpdateHint();
        Changed?.Invoke(this, EventArgs.Empty);
    }

    public void Clear()
    {
        _version++;
        foreach (var item in _items.ToArray()) Remove(item);
    }

    private void UpdateHint()
    {
        _open.IsEnabled = _items.Count < Capacity;
        _hint.Text = $"已选择 {_items.Count} / {Capacity} · 每个不超过 5 MB";
    }
}
