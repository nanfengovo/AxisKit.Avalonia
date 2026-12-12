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

    public TraceEntry? SelectedEntry => Rows.SelectedItem as TraceEntry;

    public TraceViewer()
    {
        InitializeComponent();
        SearchBox.TextChanged += (_, _) => Refresh();
        LevelBox.SelectionChanged += (_, _) => Refresh();
        Rows.SelectionChanged += (_, _) => UpdateDetail();
        Refresh();
    }

    protected override void OnPropertyChanged(AvaloniaPropertyChangedEventArgs change)
    {
        base.OnPropertyChanged(change);
        if (change.Property == JournalProperty && Rows is not null)
            Refresh();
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
        Rows.ItemsSource = entries;
        Rows.SelectedItem = previous is not null && entries.Contains(previous) ? previous : entries.FirstOrDefault();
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
        RecordTitle.Text = entry == null ? "日志详情" : $"{entry.Source}   {entry.Correlation}";
        Body.Text = entry == null ? "选择一行查看详情" :
            $"{entry.Time:yyyy-MM-dd HH:mm:ss.fff zzz}   {entry.Level}\n{entry.Summary}\n\n{entry.Detail}";
        BodyScroll.ScrollToHome();
    }
}
