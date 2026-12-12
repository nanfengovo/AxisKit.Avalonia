# 反馈组件

反馈层沿用 [SoybeanAdmin](https://github.com/soybeanjs/soybean-admin) 在应用内提供消息与对话框服务的方式，参考 [Naive UI](https://www.naiveui.com/) 的提醒、抽屉和空状态交互。一个窗口或独立区域使用一个 `FeedbackHost`。宿主拥有自己的消息队列、遮罩和焦点，不需要全局单例、原生弹窗或额外窗口。

## 选用方式

| 场景 | 组件 | 生命周期与交互 |
| --- | --- | --- |
| 重要说明、需要处理的问题 | `Alert` | 常驻布局。设置 `IsClosable` 后可关闭，收到 `Closed` 事件 |
| 操作已完成 | `ShowMessage` | 顶部短提示，不移动焦点。默认显示 4 秒，指针停留或键盘聚焦时暂停计时 |
| 需要用户作出选择 | `ShowDialogAsync` | 居中，默认聚焦取消。显式选择确认才返回 true |
| 在当前上下文查看或编辑详情 | `ShowDrawerAsync` | 靠右铺满可用高度。正文独立滚动，底部动作保持可见 |
| 查询没有匹配项 | `Empty` | 显示描述，可放置清空筛选等操作 |
| 等待结果 | `Loading` | 默认使用旋转圆环。已知进度时可设 `IsIndeterminate="False"` 和 0–100 的 `Value` |

## 使用主题

在应用中先载入 FluentTheme，再载入 `avares://AxisKit.Avalonia/Themes/AxisTheme.axaml`。主题已包含 [Feedback.axaml](../src/AxisKit.Avalonia/Feedback/Feedback.axaml)。在窗口声明 `xmlns:f="using:AxisKit.Avalonia.Feedback"`，将需要被遮罩覆盖的区域放在宿主内部。

```xml
<f:FeedbackHost x:Name="Feedback">
  <StackPanel Spacing="12" Margin="20">
    <f:Alert Title="尚有未保存的修改" Description="关闭前请保存草稿。"
             Tone="Warning" IsClosable="True" CloseLabel="关闭提醒"/>
    <f:Empty Description="没有匹配的内容">
      <Button Content="清空筛选"/>
    </f:Empty>
    <f:Loading Description="正在导入" IsIndeterminate="False" Value="48"/>
  </StackPanel>
</f:FeedbackHost>
```

`Alert` 的 `Tone` 支持 `Neutral`、`Info`、`Success`、`Warning` 和 `Error`，由 `AxisKit.Core` 定义。颜色取自主题的动态资源，同时显示轮廓图标与文案。使用具体的动作与原因描述问题。需要持续可见的错误应留在表单旁边。

## 消息与确认

宿主连接到窗口后，在 UI 线程上调用这些方法。可投递字符串、未挂载的 Avalonia 控件，或由数据模板渲染的对象。

```csharp
var id = Feedback.ShowMessage("草稿已保存", Tone.Success, TimeSpan.FromSeconds(6));
Feedback.DismissMessage(id);

var editor = new TextBox { Text = "新建分组" };
if (await Feedback.ShowDrawerAsync("编辑分组", editor, "应用", "取消"))
{
    var name = editor.Text?.Trim();
    if (await Feedback.ShowDialogAsync("应用修改", $"使用名称「{name}」？", "确认", "返回"))
        Feedback.ShowMessage("名称已更新", Tone.Success);
}
```

- 每个宿主同时容纳 3 条临时消息，超出时淘汰最早的一条。关闭按钮只影响该消息。通过 `MessageInset` 为标题栏留出空间。打开对话框或抽屉会移除旧通知，新通知显示在遮罩上方。切页时可调用 `ClearMessages()`。
- 单个宿主同时只显示一个待决界面。重复打开会抛出 `InvalidOperationException`。可用 `IsPromptOpen` 防止重复点击。批量业务应由调用方决定是否排队。
- 默认聚焦取消，Tab 在弹层内循环。Esc、取消按钮、`CancelPrompt()`、传入的 `CancellationToken` 取消以及宿主卸载都会返回 false。点击遮罩不提交，也不丢弃编辑内容。关闭时尽量把焦点还给发起控件。
- 编辑器绑定应指向草稿对象。确认后由调用方提交，取消仅关闭视图，不会撤回数据源上已经生效的双向绑定。
- 默认标题、正文与按钮均可由宿主提供。对话框宽度最多 440 DIP，抽屉最多 400 DIP，窄窗口内随宿主缩小。正文可滚动。操作区使用主题的键盘焦点光环。

## 无头状态与测试

[MessageQueue](../src/AxisKit.Core/Feedback/MessageQueue.cs) 和 [Prompt](../src/AxisKit.Core/Feedback/Prompt.cs) 不依赖 Avalonia。前者由单个调用线程维护，可注入 `TimeProvider`。调用 `Expire()` 会移除过期项并给出下一次唤醒间隔，返回 null 表示无须计时。后者接受首次确认或取消，后续重复响应返回 false。界面层按需启动单次定时器，卸载时取消计时并释放控件内容。

```sh
dotnet test tests/AxisKit.Tests --filter FullyQualifiedName~Feedback
```

测试覆盖可控时钟、容量、失效回调、Tab 与 Esc、焦点还原、控件复用、取消令牌、明暗主题和原生进度条。
