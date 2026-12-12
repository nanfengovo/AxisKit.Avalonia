# 消息与附件

在展厅搜索「消息与附件」。左侧先按置顶和分组查找会话，再在右侧处理正文。切换会话会保留每个会话的草稿。展厅使用本地文本、分支副本和模拟上传，不把文件传出设备。[完整示例](../samples/Gallery/Catalog.Messaging.cs)

```csharp
using AxisKit.Avalonia.Agents;
using AxisKit.Core.Agents.Messaging;

var threads = new ConversationIndex([new("draft", "交接记录", "今天")]);
var list = new ConversationList { Model = threads };
list.NewRequested += (_, _) => threads.Add(new(Guid.NewGuid().ToString("N"), "新会话", "今天"));
var message = new MarkdownMessage { Text = "**进度**  已完成" };
var source = new CodeBlock { Language = "csharp", Text = "var count = 3;" };
var actions = new MessageActions { MessageId = "r1", Text = message.Text };
```

| 控件 | 交互与契约 |
| --- | --- |
| ConversationList | 在限高区域使用虚拟化列表。标题、摘要、分组和 ID 均可检索。置顶、重命名、选择写入无头 ConversationIndex，主机监听 Changed。更换或移除会话前由宿主决定是否保留草稿。 |
| MarkdownMessage | 使用 Avalonia 原生文本、表格和 CodeBlock。支持标题、粗体、斜体、行内代码、引用、短列表、围栏代码、管道表格和基础数学符号。公式仅转换平方、立方、根号、乘除等常用写法，不含完整 TeX 排版。链接、图片和 HTML 留作文本，不请求外部资源。 |
| CodeBlock | 轻量词法着色、复制原文、折叠和滚动。不运行代码。 |
| MessageActions | 复制在本地完成，引用、编辑、重新生成、分支与双向反馈向宿主抛出 Requested。操作携带原消息 ID，反馈可撤销。宿主负责持久化、鉴权和真正重试。 |
| AttachmentPicker | 支持原生文件选择、拖放、PNG 缩略图、移除、进度、取消及重试。注入 UploadAsync 才显示上传操作。用户必须明确点击，控件不会随消息自动上传。 |

## 流式与安全边界

- AgentChatView 已使用 MarkdownMessage。流式期间沿用纯文本，结束后只解析一次。若希望完整操作栏，在挂载前订阅 AgentChatView.ActionRequested，按 Turn.RunId 核对所选轮次。
- MarkdownDocument 对超过 65,536 个 UTF-16 码元的输入拒绝解析。控件回退纯文本。最多分成 96 个块，表格累计最多 128 个单元格，每表不超过 12 列。超出范围的内容保留文本。语法高亮和行内富文本均有节点预算。
- 附件草稿最多 5 个，每个大于 0 且不超过 5 MiB。先检查 PNG 的尺寸，边长不超过 2048 像素才预览。其他格式保留文件名和大小。宿主应根据用户和服务策略复核实际内容，文件名不可信。上传回调只在用户点击后收到文件、进度接口与取消令牌。返回值为宿主签发的非空回执，取消后迟到的回执不会覆盖重试结果。
- 组件卸载后取消进行中的传输。退出登录、关闭会话或释放控件时调用 Clear 释放本地草稿及预览。取消不代表服务器已删除文件，清理由宿主负责。
