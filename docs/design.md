# AxisKit 桌面设计规范 · 0.3

让用户先看清对象与当前状态，再决定下一步操作。基础控件负责输入和反馈，组合控件提供表格、日志和活动视图，业务含义由宿主提供。参考 [产品和市场调研](research.md)，可运行示例见 [组件展厅](../samples/Gallery)。

## 中性明暗主题

深色版参考 [ShadUI 的双主题示例](https://raw.githubusercontent.com/accntech/shad-ui/main/docs/hero.png)。背景、面板和输入框均使用中性灰阶。明暗切换保持布局、控件尺寸和操作语义不变。主按钮与图标要同时反色。使用 [动态资源](../src/AxisKit.Avalonia/Themes/AxisTheme.axaml) 变更局部主题时成对覆盖前景与背景。

| 资源 | 浅色 | 深色 | 用途 |
| --- | --- | --- | --- |
| AxisCanvas | `#FAFAFA` | `#0A0A0A` | 桌面与目录底色 |
| AxisPanel | `#FFFFFF` | `#171717` | 一级容器 |
| AxisField / AxisFieldStroke | `#FFFFFF / #D4D4D4` | `#1D1D1D / #414141` | 输入区域与边界 |
| AxisSubtle / AxisStroke | `#F5F5F5 / #E2E2E2` | `#232323 / #323232` | 详情底色、表头、细分隔线 |
| AxisText / AxisMuted | `#171717 / #646464` | `#FAFAFA / #ACACAC` | 正文、注释 |
| AxisAction / AxisOnAction | `#171717 / #FAFAFA` | `#EDEDED / #151515` | 主操作背景与文字、图标 |
| AxisActionHover / AxisActionPressed | `#303030 / #434343` | `#DADADA / #C4C4C4` | 主操作悬停与按下 |

[对比度测试](../tests/AxisKit.Tests/ThemeTests.cs)在已挂载的窗口内切换明暗，校验主操作、复选勾、辅助文案和状态文字的指定前景背景组合达到 4.5∶1。测试只覆盖列入断言的组合，宿主覆盖颜色后需自行复核。

## 参考与取舍

| 源 | 采用 | 在桌面端的适配 |
| --- | --- | --- |
| [SoybeanAdmin](https://github.com/soybeanjs/soybean-admin) 的主题变量、紧凑表单、页头和表格 | 明暗面板、留白层级、状态语义 | 58 高标题区、固定任务输入区和可缩放工作区。把模态日志抽屉改成常驻可选择文本的详情栏 |
| [Naive UI](https://www.naiveui.com/) 的标签、步骤和输入框 | 可辨识的状态、标签与字段并置 | 键盘选行，焦点交给原生控件。状态文字由应用本地化 |
| [Avalonia](https://github.com/AvaloniaUI/Avalonia) | 样式选择器、动态资源、可替换模板 | 原生控件负责焦点、输入和剪贴板，Core 仅存状态 |
| [Three.js OrbitControls](https://threejs.org/docs/#examples/en/controls/OrbitControls) | 以目标为中心的相机 | 在 CPU 投影立体几何，保留正交比例和固定字号标签 |
| [AG-UI 事件](https://docs.ag-ui.com/concepts/events) 和 [A2UI](https://a2ui.org/) | 运行与展示分离 | 消息先进入无头模型。外部动作必须由宿主显式处理 |

所有示例均使用合成数据。组件没有调度策略、网络权限、业务 DTO 或对外命令。

## 视觉基线

- 采用 4 DIP 基线。相邻控件 8，相关组 12，区块内边距 16，工作台边距 20–24。面板半径 12，输入与按钮 6，描边 1。避免阴影叠层。
- 窗口标题 19–20，页面标题 26/半粗，区块 15/半粗，正文 13–14，辅助信息 12。使用系统字体，时间保留毫秒，长标识可以复制。关键状态同时显示文本和标记。
- 主题资源见 [AxisTheme.axaml](../src/AxisKit.Avalonia/Themes/AxisTheme.axaml)。画布、表面、描边、正文、次要文字分层。主操作通过反色建立层级，普通操作使用细描边，次要操作用低对比底色或无底色。绿色表示成功，琥珀表示需注意，红色表示失败。明暗模式分别定义对比度，品牌色不直接充当正文。
- 一般交互最小高度 32，紧凑按钮 28，关键提交建议 38 以上。保持 Fluent 焦点环。Tab 按布局顺序，方向键选记录，文本可复制。不要依赖悬停展示唯一信息。
- 桌面工作台优先保留活动步骤与错误。宽屏中置视口，侧栏 240–300，日志摘要与详情并排。有限空间先压缩视口和次要描述，必要时改用分区滚动。宿主应明确最小窗口尺寸。
- 等待时标明来源和操作。运行时冻结会改变当前操作的字段，避免重复提交。空结果与查询失败分开展示。断连后保留最后一帧和时间，恢复先同步快照。结束后保留记录，允许重新选择和筛选。
- 自动刷新尊重用户选择。新增记录顶置，选定旧行后只要它仍在结果里就保留选中。勾选「跟随最新」会自动显示新记录，手动选中旧行时暂停跟随。详情使用纯文本。调用方在入库前剪裁或脱敏敏感字段。

## 通用控件与扩展分层

组件库服务桌面应用的通用交互，业务工作台由使用者组装。[Ant Design 组件总览](https://ant.design/components/overview/) 提供信息组织的参考，[SoybeanAdmin 主题设置](https://docs.soybeanjs.cn/zh/guide/theme/config.html) 提供主题与布局配置的参考。沿用通用操作、数据录入、表格工具栏、异常与空状态的分组。所有图标路径、模板和样例单独实现，未移植前端的样式或资源。

| 分组 | 可直接使用的组件 | 使用约定 |
| --- | --- | --- |
| 通用 | ActionButton、LineIcon | 文字说明动作。纯图标使用 icon-only，补充 AutomationProperties.Name 和 ToolTip.Tip |
| 布局与导航 | SurfaceCard、NavMenu、Breadcrumb | 卡片标题最多一行，附加操作放 Extra。菜单键稳定，搜索过滤保留已选 key |
| 数据录入 | [Input、SearchSelect、FormField、Segmented、NumberInput](forms.md) | 必填、说明和校验结果跟随输入控件。少量互斥值直接显示，需要搜索时用列表 |
| 数据展示 | [DataTable、Pagination、Statistic](data.md)、Avatar、StatusBadge、FlowTimeline、TraceViewer | 小型本地数据使用稳定行键。大量数据由宿主分页。指标要带单位，时间写明来源 |
| 反馈 | [Alert、Empty、Loading、FeedbackHost](feedback.md) | 操作提示短暂显示，错误保留可读说明。对话框确认决定，抽屉编辑上下文 |
| 扩展 | [SceneViewport、TrendPlot](scene.md)、[AgentActivityView、AgentSession、A2UiView、AgUiRun](agents.md) | 宿主提供经过验证的数据，扩展不依赖任何业务服务 |

### 按钮的尺寸和状态

| 尺寸 | 最小高度 | 文字 | 水平内边距 | 场景 |
| --- | ---: | ---: | ---: | --- |
| Small | 28 | 12 | 9 | 表格工具栏、独立代码操作 |
| Medium | 34 | 继承，默认 13 | 14 | 一般操作 |
| Large | 42 | 15 | 18 | 关键提交 |

默认中号。最小高度 28 的紧凑操作旁边保留 8 DIP 间隔。按钮有 Default、Primary、Subtle、Text、Danger 五种语义。悬停与按下使用两级遮罩。IsBusy 和 IsEnabled 均能阻止重复命令。危险操作要由宿主根据实际后果选择确认方式。使用标准 Button.Command 与 CommandParameter，键盘按 Enter 或空格触发。

### 宿主自定义

1. 只需要行为时引用 AxisKit.Core。NavigationState、TableState、OptionSearch、FieldRules、反馈状态、协议和相机模型均不访问 Avalonia。
2. 使用 Avalonia 外观时先加载 FluentTheme，再加载 AxisTheme。覆盖局部 DynamicResource 即可定制色彩，也可替换控件模板或数据模板。输入与选择保留原生编辑和焦点能力。
3. 以展厅中每页的可复制示例为起点。命名空间前缀 c、f、d、o、s 依次对应 AxisKit.Avalonia 下的 Controls、Forms、Data、Feedback、Scene。C# 片段使用相应命名空间和 AxisKit.Core 下的模型。
4. 默认展厅面向桌面，最小 950 × 640。左栏 216，可折叠，主区可滚动。组合场景示例与宿主应用各自定义最小窗口。图标使用 24 单位画布、1.8 单位圆头描边。

## 交互约定

- **导航与表格**。目录只显示简短名称和图标，英文别名仍可检索。⌘ K 或 Ctrl K 聚焦搜索，Enter 进入首个匹配项，Esc 清空。表格保留轻量行分隔，搜索和状态筛选独立，筛选后回到第一页。键盘用户可以操作列标题。
- **动作**。同一任务区只保留一个主要动作。按钮忙碌时禁止重复触发。危险或不可撤销的决定必须有明确对象与后果。禁用原因和校验失败信息要放在相邻位置。
- **空间核对**。虚线代表建议，实线代表选择。两者有独立身份，配合对象名和文字状态。鼠标拖动改变相机，点选改变当前对象，显式确认才会结束本地核对。若目标失效，必须回到未确认状态。
- **工具授权**。参数可展开并复制，决定只对那一次申请有效。显示允许、拒绝、取消各自的结果，收到决定后仍要等待工具返回。真实授权由宿主实施。
- **窄窗口**。展厅的 950 × 640 模式保留操作按钮和日志全文，纵向滚动查看剩余内容。索引使用两列，常规窗口使用三列。业务宿主另行确定其工作区最小宽度。

## 工作台交互细节

- 选择与确认放在不同位置。建议旁的「选中建议」只改变视口选择。底部「确认核对」位置和名称固定，匹配且对象有效时才能按下，提交时再检查一次。取消或重新开始会清理旧选择。工具调用结果由另一个事件更新。
- 动态对象使用点标记、引线与标签，地标只绘制贴近地面的文字。空间不足时先保留选中项和建议项。视口获得焦点后按 T 俯视、Home 复位、PgUp / PgDn 循环选择。
- 日志正文按 18 DIP 行高分配整行空间，右边留出 16 DIP。详情栏按钮采用紧凑的 26 DIP 点击区。复制始终取原始详情，格式化只影响当前显示，适用于不超过 65,536 个 UTF-16 代码单元且可解析的 JSON 对象或数组。完整时间在标题提示中。
- 必填且没有空值业务含义的选择器使用 `AllowClear="False"`，允许为空的字段继续提供清除操作。数字输入框两枚步进按钮各宽 26 DIP，箭头为 12 × 6 DIP。
- 搜索框在空值时显示对应平台的键帽。桌面用 ⌘ K 或 Ctrl K，浏览器用 /，避免占用浏览器的地址栏快捷键。
