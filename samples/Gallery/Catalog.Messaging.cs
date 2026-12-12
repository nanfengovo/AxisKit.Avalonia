using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using AxisKit.Avalonia.Agents;
using AxisKit.Avalonia.Controls;
using AxisKit.Avalonia.Forms;
using AxisKit.Core;
using AxisKit.Core.Agents.Messaging;

namespace Gallery;

public partial class CatalogView
{
    private void Messaging()
    {
        var index = new ConversationIndex([
            new("time", "对比路线耗时", "今天", "检查两种方案", true),
            new("notes", "复核清单", "今天", "核对路线与现场状态"),
            new("report", "交接说明", "昨天", "记录交付事项与依据")
        ]);
        var drafts = new Dictionary<string, string>();
        var content = new Dictionary<string, string>
        {
            ["time"] = """
                **建议保留原路线**，确认通行状态后再切换。按 $t = s ÷ v$ 估算匀速耗时。

                | 方案 | 距离 | 耗时 |
                | --- | --- | --- |
                | 当前路线 | 84 m | 42 s |
                | 建议路线 | 54 m | 27 s |

                ```csharp
                var seconds = 54 / 2;  // 27 s
                ```
                """,
            ["notes"] = """
                ### 切换前复核
                - 查看 `B-03` 当前状态
                - 确认全程没有临时障碍
                > 复核完毕后，再决定是否采用新路线。
                """,
            ["report"] = """
                ### 交接记录
                已完成现场快照核对，建议路线暂未采用。
                ```json
                { "reference": "B-03", "confirmed": false }
                ```
                """
        };
        var list = new ConversationList { Model = index };
        var header = new TextBlock { FontWeight = FontWeight.SemiBold, TextTrimming = TextTrimming.CharacterEllipsis };
        var message = new MarkdownMessage();
        var actions = new MessageActions();
        var draft = new Input { Placeholder = "输入问题，或选择引用、编辑和分支" };
        var submit = Action("发送", null, ButtonKind.Primary, Glyph.Send);
        var history = new ScrollViewer { Content = Stack(false, message, actions) };
        var main = new Grid { RowDefinitions = new("Auto,*,Auto"), RowSpacing = 12 };
        var bar = new Grid { ColumnDefinitions = new("*,Auto"), ColumnSpacing = 8 };
        Grid.SetColumn(submit, 1);
        bar.Children.AddRange([draft, submit]);
        var heading = new Grid { ColumnDefinitions = new("*,Auto") };
        var badge = Badge("本地演示", Tone.Neutral);
        Grid.SetColumn(badge, 1);
        heading.Children.AddRange([header, badge]);
        Grid.SetRow(history, 1);
        Grid.SetRow(bar, 2);
        main.Children.AddRange([heading, history, bar]);
        var sidebar = new Border
        {
            BorderThickness = new Thickness(0, 0, 1, 0), Child = list, Padding = new Thickness(0, 0, 16, 0)
        };
        sidebar.Bind(Border.BorderBrushProperty, sidebar.GetResourceObservable("AxisStroke"));
        var grid = new Grid { ColumnDefinitions = new("232,*"), ColumnSpacing = 18, Height = 480 };
        Grid.SetColumn(main, 1);
        grid.Children.AddRange([sidebar, main]);
        var messageIds = new Dictionary<string, string>();
        string? previous = null;
        void Display()
        {
            var id = index.SelectedId!;
            if (previous != id)
            {
                if (previous != null) drafts[previous] = draft.Text ?? "";
                previous = id;
                draft.Text = drafts.GetValueOrDefault(id, "");
                history.ScrollToHome();
            }
            header.Text = index.Entries.Single(e => e.Id == id).Title;
            actions.MessageId = messageIds.GetValueOrDefault(id, id);
            actions.Text = message.Text = content[id];
        }
        index.Changed += (_, _) => Display();
        void AddThread(string title, string body)
        {
            var key = Guid.NewGuid().ToString("N");
            content.Add(key, body);
            index.Add(new(key, title, "今天", "本地演示"));
        }
        list.NewRequested += (_, _) => AddThread("新会话", "发送一条提问，预览本地回复。");
        var revision = 1;
        submit.Click += (_, _) =>
        {
            if (string.IsNullOrWhiteSpace(draft.Text)) return;
            messageIds[index.SelectedId!] = Guid.NewGuid().ToString("N");
            content[index.SelectedId!] = $"> {draft.Text}\n\n已收到问题。本地示例保留草稿和分支，不连接外部服务。";
            draft.Text = "";
            Display();
        };
        actions.Requested += (_, request) =>
        {
            switch (request.Kind)
            {
                case MessageActionKind.Edit: draft.Text = request.Text.Split('\n')[0].TrimStart('>', ' '); draft.Focus(); break;
                case MessageActionKind.Quote: draft.Text += $"> {request.Text.Split('\n')[0]} "; draft.Focus(); break;
                case MessageActionKind.Regenerate:
                    messageIds[index.SelectedId!] = Guid.NewGuid().ToString("N");
                    content[index.SelectedId!] = $"**第 {++revision} 版** · 等待现场复核。\n\n" + request.Text;
                    Display();
                    history.ScrollToHome();
                    break;
                case MessageActionKind.Branch: AddThread("分支 · " + header.Text, request.Text); break;
                default: Feedback.ShowMessage(request.Kind == MessageActionKind.ClearFeedback ? "已撤销反馈" : "已记录本次反馈", Tone.Success); break;
            }
        };
        Display();
        Example("会话与富文本", grid, """
            var threads = new ConversationList { Model = index };
            var message = new MarkdownMessage { Text = reply };
            var actions = new MessageActions { MessageId = id, Text = reply };
            actions.Requested += (_, action) => Handle(action);
            """);
        var files = new AttachmentPicker
        {
            UploadAsync = async (_, progress, token) =>
            {
                for (var i = 1; i <= 20; i++)
                {
                    await Task.Delay(100, token);
                    progress.Report(i * 5);
                }
                return Guid.NewGuid().ToString("N");
            }
        };
        files.Add(new MessageAttachment("route.json", """{"duration":27}"""u8.ToArray()));
        Example("附件 · 仅模拟本地进度", files, """
            var picker = new AttachmentPicker { UploadAsync = Upload };
            picker.Changed += (_, _) => Inspect(picker.Attachments);
            """);
    }
}
