# 桌面组件与 Agent 交互调研

本次比较围绕三个实际任务展开。桌面用户如何从概况找到一条记录，如何在三维中确认建议指向的对象，如何区分授权和真正的执行结果。样本包含开源组件、在线后台和协议规范。这是交互与实现方式比较，未统计市场份额或做用户访谈。

## 参考产品与取舍

布局与交互以现有前端和 SoybeanAdmin 为准。下表中的 Agent 产品只供比较输入、取消和步骤反馈等单项交互。

| 参考 | 观察 | AxisKit 的取舍及检验方法 |
| --- | --- | --- |
| 现有管理前端的工作区、表单和列表 | 页头与页签常驻，紧凑表单按列对齐，查询条件和批量操作分区。 | 在展厅编辑草稿，调整宽度、收起侧栏并切换页签，核对输入内容及反馈位置。公开示例只使用合成数据。 |
| [SoybeanAdmin 首页](https://naive.soybeanjs.cn/home) 与 [主题配置](https://docs.soybeanjs.cn/zh/guide/theme/config.html) | 实际浏览了首页与 Pro Naive UI 的[远程加载表格](https://naive.soybeanjs.cn/pro-naive/table/remote)。固定页头和侧栏，概况四列、主体主次分栏。暗色表格分离筛选区、表头、数据行和底部分页。 | 保留稳定导航、快捷操作与扫描顺序。桌面使用可折叠的目录和键盘搜索。小型本地表只显示即时过滤，大型查询由宿主组合表单；远程请求不进入表格组件。 |
| [ShadUI 示例图](https://raw.githubusercontent.com/accntech/shad-ui/main/docs/hero.png) 与 [Avalonia 实现说明](https://github.com/accntech/shad-ui) | 近黑背景、略亮的卡片、细边框、反色主要动作。图表靠明度区分层级。 | 主操作单独配前景色。对照同一页明暗截图，确认图标与文字随按钮反色、表面没有蓝色叠层。用内嵌侧栏承载可检索的中文组件目录。 |
| [shadcn/ui Theming](https://ui.shadcn.com/docs/theming) | 前景与背景成对，暗色复用相同语义名。 | 定义 AxisAction / AxisOnAction 等成对资源。悬停、按下和输入焦点分别定义，动态切换不重新创建控件。 |
| [Avalonia 控件主题](https://docs.avaloniaui.net/docs/basics/user-interface/styling/control-themes) | 使用者按任务找到控件，模板和行为可分开演进。 | 分类索引、同页交互与可复制代码。状态对象独立于 Avalonia，原生输入保留输入法、焦点和键盘行为。 |
| [Ant Design X ThoughtChain](https://x.ant.design/components/thought-chain/) | 用带状态的节点表达运行过程，详细信息可以收起。 | 只呈现可观察的步骤和工具入参、结果。长参数默认折叠，错误和待决定事项保持可见。 |
| [AI Elements Tool](https://elements.ai-sdk.dev/components/tool) 与 [Confirmation](https://elements.ai-sdk.dev/components/confirmation) | 工具运行与答复请求分别建模，输入、输出和失败信息分开展示。 | 工具参数完结时等待明确的授权请求。测试同意后还未收到结果、拒绝、取消和重复点击。 |
| [assistant-ui Tool approvals](https://www.assistant-ui.com/docs/tools/tool-approvals) | 运行端提出授权请求，前端提交决定。决定和后续工具结果独立。 | 组件只发本地事件。传输、授权策略、过期、持久化和去重由宿主实现。离线样例明确标记，避免授权产生真实操作。 |
| [AG-UI Events](https://docs.ag-ui.com/concepts/events) 与 [A2UI Messages](https://a2ui.org/concepts/messages/) | 前者表达事件顺序和工具生命周期，后者以目录和组件树描述界面。 | 运行状态可驱动任意模板，界面声明只进入白名单渲染器。用已登记的本地动作连接两者，未知组件或动作不能反射创建对象或调用命令。 |
| [Three.js Raycaster](https://threejs.org/docs/pages/Raycaster.html) | 拾取要处理遮挡和前后顺序。 | 在 CPU 投影视图使用稳定对象身份。把机器建议和人工选中分别绘制，键盘和鼠标均可核实目标。 |

## 从组件对照到 v0.3 验收

| 参考设计 | 对桌面交互的影响 | 可复现检查 |
| --- | --- | --- |
| [Ant Design X Sender](https://x.ant.design/components/sender/) 组合输入与取消 | 输入文字与实体引用分别建模。空间点选和键盘都能构建引用，宿主可重新核对 ID | 输入 @ 或 /，切换实体、移除引用并停止生成。更换候选后发送，核对已失效 ID 被剔除 |
| [Foxglove 3D 面板](https://docs.foxglove.dev/docs/visualization/panels/3d) 的分层观察与对象查看 | 让用户在同一相机下面比较当前路线和建议。建议保留独立的虚线样式和时间差 | 关闭地标层，尝试定位地标。切换三视图再变更路线进度，核实浮窗追随可见对象 |
| [AG-UI 事件](https://docs.ag-ui.com/concepts/events) 与 [AI Elements Tool](https://elements.ai-sdk.dev/components/tool) 的运行阶段 | 使用公开进度摘要。展示宿主快照差异。将工具授权和执行结果分开 | 发送 `/调整采样 22`。修订卡与审批卡应一致，批准前共享状态仍为旧值。另一个工具示例在同意后可模拟服务失败 |
| [A2UI 数据模型](https://a2ui.org/concepts/data-flow/) 与 [目录](https://a2ui.org/concepts/components/) | 协议目录描述可用组件，应用仍需定义动作权限。扩展卡放在单独的本地目录 | 默认目录拒绝复合卡。按批次送入完整声明，检查骨架、指标、修订、证据与实体卡。点击证据只定位关联日志 |
| [SoybeanAdmin](https://github.com/soybeanjs/soybean-admin) 布局与表格 | 以页签保留并行任务。把全局主题和行高分别设置。把表格的选中身份与单元格格式化分离 | 同页十万行勾选末行，核对未显示的行没有被批量格式化。该检查只验证格式化次数，不代表滚动帧率 |

## 从使用场景反推组件边界

- 概况页先给指标与当前上下文，再给主视图和活动详情。表单按类型渐进显示字段。列表保存筛选，日志按关联标识查看详情。上述用法用合成样例展示，领域字段保留在应用内。
- **推荐 → 核实 → 决定 → 结果**。推荐只改变提示。操作者可以选错、清空、重新选择。宿主在提交时复核目标与当前运行，执行成功需要独立证据。工具授权和本地场景核对各有一个例子。
- **可替换性**。不需要对话框时可单测 Core。没有三维空间时保留对象 ID 和状态文字。不能运行工具时仍可只读查看历史。业务应用自行选择是否建立模型连接。
- **复核路径**。切换明暗，输入英文别名过滤目录，Esc 清空，Tab 检查焦点。将窗口收窄，切换表格排序和分页，再检查选中行、长文本和空结果。打开空间示例，分别试选错对象、正确对象、取消和重放。查看 [协议边界](agents.md) 和 [空间组件](scene.md) 了解已实现的子集。

引用用于设计研究。资源、控件模板、示例和图形独立实现。
