using System.Text;
using System.Text.Json;
using Avalonia;
using Avalonia.Controls;
using AxisKit.Core;

namespace AxisKit.Avalonia.Controls;

/// <summary>Set Journal when changing contexts, then call Refresh on the UI thread after a batch.</summary>
public partial class TraceViewer : UserControl
{
    public static readonly StyledProperty<TraceJournal?> JournalProperty =
        AvaloniaProperty.Register<TraceViewer, TraceJournal?>(nameof(Journal));

    public TraceJournal? Journal
    {
        get => GetValue(JournalProperty);
        set => SetValue(JournalProperty, value);
    }

    public string? Query
    {
        get => SearchBox.Text;
        set => SearchBox.Text = value;
    }

    public bool FollowLatest
    {
        get => Follow.IsChecked == true;
        set => Follow.IsChecked = value;
    }

    private bool _refreshing;
    private TraceEntry? _displayed;
    private string? _indented;
    private bool _format;

    public TraceEntry? SelectedEntry => Rows.SelectedItem as TraceEntry;

    public TraceViewer()
    {
        InitializeComponent();
        BodyArea.SizeChanged += (_, e) =>
        {
            // Keep the last baseline clear of the bottom edge at rest.
            var height = e.NewSize.Height;
            BodyScroll.Height = height < Body.LineHeight ? height : Math.Floor(height / Body.LineHeight) * Body.LineHeight;
        };
        CopyDetail.Click += CopyRaw;
        FormatDetail.Click += (_, _) =>
        {
            _format = !_format;
            DisplayBody();
        };
        SearchBox.TextChanged += (_, _) => Refresh();
        LevelBox.SelectionChanged += (_, _) => Refresh();
        Follow.IsCheckedChanged += (_, _) => { if (FollowLatest) Refresh(); };
        Rows.SelectionChanged += (_, _) =>
        {
            if (_refreshing) return;
            if (Rows.SelectedIndex > 0) FollowLatest = false;
            UpdateDetail();
        };
        Refresh();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == JournalProperty && Rows is not null)
            Refresh();
    }

    /// <summary>Reveal the newest visible record with this correlation and pause following.</summary>
    public bool SelectByCorrelation(string id)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(id);
        Refresh();
        for (int i = 0; i < Rows.ItemCount; i++)
        {
            if (Rows.Items[i] is not TraceEntry entry || entry.Correlation != id) continue;
            FollowLatest = false;
            Rows.SelectedIndex = i;
            Rows.ScrollIntoView(i);
            return true;
        }
        return false;
    }

    public void Refresh()
    {
        Tone? tone = LevelBox.SelectedIndex switch
        {
            1 => Tone.Info,
            2 => Tone.Success,
            3 => Tone.Warning,
            4 => Tone.Error,
            5 => Tone.Neutral,
            _ => null
        };
        var previous = SelectedEntry;
        var entries = Journal?.Snapshot(SearchBox.Text, tone) ?? [];
        var scroll = BodyScroll.Offset;
        _refreshing = true;
        try
        {
            var unchanged = ReferenceEquals(Rows.ItemsSource, entries);
            Rows.ItemsSource = entries;
            var index = -1;
            if (!FollowLatest && previous is not null)
                index = unchanged ? Rows.SelectedIndex : Rows.Items.IndexOf(previous);
            Rows.SelectedIndex = index >= 0 || entries.Count == 0 ? index : 0;
            if (FollowLatest && entries.Count > 0 && Rows.IsLoaded) Rows.ScrollIntoView(0);
        }
        finally { _refreshing = false; }
        Empty.IsVisible = entries.Count == 0;
        Empty.Text = tone != null || !string.IsNullOrWhiteSpace(SearchBox.Text) ? "没有匹配的记录" : "暂无记录";
        CountText.Text = $"{entries.Count} 条";
        UpdateDetail();
        if (previous != null && previous == SelectedEntry)
            BodyScroll.Offset = scroll;
    }

    private void UpdateDetail()
    {
        var entry = SelectedEntry;
        if (ReferenceEquals(entry, _displayed) && Body.Text != null) return;
        _displayed = entry;
        RecordTitle.Text = entry == null ? "日志详情" : $"{entry.Source}   {entry.Correlation}";
        ToolTip.SetTip(RecordTitle, entry == null ? null : $"{RecordTitle.Text}   {entry.Time:yyyy-MM-dd HH:mm:ss.fff zzz}");
        _indented = FormatJson(entry?.Detail);
        FormatDetail.IsVisible = _indented != null;
        CopyDetail.IsEnabled = !string.IsNullOrEmpty(entry?.Detail);
        CopyDetail.Icon = Glyph.Copy;
        ToolTip.SetTip(CopyDetail, "复制原文");
        DisplayBody();
    }

    private void DisplayBody()
    {
        var entry = _displayed;
        var formatted = _format && _indented != null;
        ToolTip.SetTip(FormatDetail, formatted ? "显示原文" : "格式化 JSON");
        FormatDetail.Kind = formatted ? ButtonKind.Subtle : ButtonKind.Text;
        Body.Text = entry == null ? "选择一行查看详情" :
            $"{entry.Clock}   {entry.Level}   {entry.Summary}\n{(formatted ? _indented : entry.Detail)}";
        BodyScroll.ScrollToHome();
    }

    private static string? FormatJson(string? raw)
    {
        if (raw is not { Length: > 0 and <= 65536 } || raw.AsSpan().TrimStart() is not ['{' or '[', ..])
            return null;
        try
        {
            using var document = JsonDocument.Parse(raw);
            using var buffer = new MemoryStream();
            using (var writer = new Utf8JsonWriter(buffer, new JsonWriterOptions
            {
                Indented = true,
                Encoder = System.Text.Encodings.Web.JavaScriptEncoder.UnsafeRelaxedJsonEscaping
            }))
                document.WriteTo(writer);
            return Encoding.UTF8.GetString(buffer.GetBuffer(), 0, (int)buffer.Length);
        }
        // Parse can accept an escaped, unmatched UTF-16 surrogate that WriteTo rejects.
        catch (Exception ex) when (ex is JsonException or InvalidOperationException or EncoderFallbackException
            or ArgumentException { InnerException: EncoderFallbackException })
        {
            return null;
        }
    }

    private async void CopyRaw(object? sender, global::Avalonia.Interactivity.RoutedEventArgs args)
    {
        var entry = _displayed;
        if (entry == null) return;
        try
        {
            var clipboard = TopLevel.GetTopLevel(this)?.Clipboard ?? throw new InvalidOperationException();
            await clipboard.SetTextAsync(entry.Detail);
            if (!ReferenceEquals(entry, _displayed)) return;
            CopyDetail.Icon = Glyph.Check;
            ToolTip.SetTip(CopyDetail, "已复制原文");
        }
        catch (Exception)
        {
            if (!ReferenceEquals(entry, _displayed)) return;
            CopyDetail.Icon = Glyph.Close;
            ToolTip.SetTip(CopyDetail, "剪贴板不可用，可手动选择并复制");
        }
    }
}
