# AxisKit.Avalonia

**面向桌面应用的通用 Avalonia UI 组件库。** 通过无头状态模型、可替换模板和明暗主题构建表单、导航、表格与反馈交互。可选的三维视口、事件追踪、AG-UI 与 A2UI 组件用于组合更复杂的工作台。

A native Avalonia component library with a headless .NET core, themeable primitives, forms, navigation, data tables and feedback. Optional controls add 3D views, traces and a focused subset of AG-UI and A2UI.

**[在线体验 · 打开 WebAssembly 展厅](https://nanfengovo.github.io/AxisKit.Avalonia/)**　按 `/` 打开命令面板，输入 `Agent`、`3D` 或 `Table` 后按回车。首次访问需要下载运行时。页面只使用合成数据。

[设计规范](docs/design.md) · [产品调研与取舍](docs/research.md) · [兼容性与 NativeAOT](docs/compatibility.md) · [表单](docs/forms.md) · [数据展示](docs/data.md) · [反馈](docs/feedback.md) · [3D 与趋势图](docs/scene.md) · [Agent 对话与能力目录](docs/agent-ecosystem.md) · [AG-UI 与 A2UI](docs/agents.md) · [展厅源码](samples/Gallery) · [MIT](LICENSE)

## Agent 工作台 · v0.4.0

[22 个控件的交互清单与源码](docs/agent-workbench.md)覆盖六个页面。试试搜索「空间协作」，在三维视口点选对象，给它添加批注，带着引用提问，再拖动双视图的时间轴核对方案差异。打开「运行检查」，选择一条异常事件，按帧回看发生了什么。

[消息与附件](docs/messaging.md) · [工具管理与授权](docs/agent-tools.md) · [多助手协作](samples/Gallery/Catalog.Team.cs) · [空间协作](docs/spatial-agents.md) · [运行检查与提示词编辑](samples/Gallery/Catalog.Diagnostics.cs)

![空间批注、实体引用与同步回放](docs/spatial.png)

可选包 **AxisKit.Hosting** 为应用提供[文本流和本地会话](docs/chat-host.md)、[本地技能目录](docs/agent-tools.md)、[MCP 客户端](docs/mcp-client.md)和 [A2A 文本任务客户端](docs/a2a-client.md)。UI 包和在线展厅均不依赖它。应用持有连接配置与凭据，负责鉴权和执行。

在展厅搜索 `MCP` 可进入「Agent 对话」。选择「估算耗时」，点击建议并发送，随后可停止接收或继续提问。演示使用合成目录和本地事件流。[查看宿主接入示例](samples/Gallery/Catalog.Chat.cs)。

![深色工作台，三维选择和人工核对](docs/dark.png)

<details>
<summary>组件索引、表格、Agent 工具与浅色工作台</summary>

![可交互的组件总览](docs/overview.png)

![深色表格](docs/table.png)

![三维视口与预测路线](docs/scene.png)

![Agent 对话与能力选择](docs/chat.png)

![多助手委派与报告差异](docs/team.png)

![Agent 工具](docs/agent.png)

![浅色工作台](docs/gallery.png)

</details>

## 运行展厅

需要 **.NET 10 SDK** 和桌面图形环境。示例使用 **Avalonia 11.3.23**。在仓库根目录运行以下命令。

```sh
dotnet run --project samples/Gallery
```

展厅默认打开深色工作台。右上角可切换明暗。所有示例在本机使用合成数据，无需模型密钥或外部服务。

1. **浏览组件**。点击「浏览组件」或按 ⌘ K / Ctrl K 搜索中英文名称，进入示例查看和复制用法。展开筛选栏，按类型、负责人和状态筛选表格。勾选多行，调整行高、可见列和每页条数。页签保留本次会话中的输入和滚动位置。
2. **核对场景**。拖动旋转，滚轮缩放，滑块改变路径进度。点击车辆或按 PageDown 切换对象，Esc 清空。虚线表示建议，实线表示人工选择。先选择 V-01，再点击「确认核对」。日志详情可格式化 JSON 或复制原文。右上角「独立预览」打开另一个本地实例。
3. **从空间发起指令**。打开「三维视口」，使用图层开关、坐标轴和跟随浮窗。切到「Agent 工具」，点选对象，发送 `/调整采样 22`。观察骨架占位、步骤摘要与参数审批。选择「定位日志」核对来源。
4. **审核工具**。滚动到「工具审批与执行结果」。查看调用参数，允许一次、拒绝或取消。随后任选「接收模拟结果」或「模拟服务失败」，对照决定、返回与运行终态。

[WebAssembly 版](samples/Gallery.Browser)与桌面展厅共用视图。浏览器内按 `/` 搜索，单页显示，不打开桌面窗口。

在 macOS 图形会话中可执行 `./scripts/package-macos.sh --verify`，需要 Xcode 命令行工具与 .NET 10。脚本生成 `artifacts/AxisKit Gallery.app`，进行本机临时签名和启动验证。应用依赖本机运行时，未做公证。

## 分层与控件

| 无头层 [AxisKit.Core](src/AxisKit.Core) | 展示层 [AxisKit.Avalonia](src/AxisKit.Avalonia) | 用途 |
| --- | --- | --- |
| NavigationState | NavMenu、Breadcrumb、CommandPalette | 导航、分组与中英文搜索 |
| 原生操作与布局 | ActionButton、LineIcon、SurfaceCard、Avatar、Spinner、Skeleton、RevealPanel | 按钮尺寸、语义、忙碌状态，图标与内容容器 |
| FieldRules、OptionSearch | FormField、Input、NumberInput、SearchSelect、Segmented | 校验、过滤和键盘交互 |
| TableState、RemoteTableState、PageState | ProTable、DataTable、Pagination、Statistic | 本地排序、搜索、按需显示行、宿主查询与分页 |
| Prompt、MessageQueue | FeedbackHost、Alert、Empty、Loading | 对话框、抽屉、短提示和页面反馈 |
| `Tone`、`FlowStep` | `StatusBadge`、`FlowTimeline` | 用文字和颜色标记状态，按宿主给定的顺序展示步骤 |
| `TraceJournal`、`TraceEntry` | `TraceViewer` | 限量存储，按关键字和级别过滤，查看可复制的详情 |
| `SceneFrame`、`SceneCamera`、`GhostPathLayer` | `SceneViewport`、`SceneHud`、`SpatialAnchorPopover` | 将世界坐标投影到屏幕，叠加路径、标记和立体对象 |
| 等间隔数值序列 | `TrendPlot` | 纵轴带单位，缺失值处断开，紧凑布局隐藏刻度 |
| `AgentSession`、`AgentTool` | `AgentActivityView`、`AgentToolCard` | 展开工具参数、单次授权、区分用户决定与服务结果 |
| `AgUiRun` | 映射到 `FlowTimeline` | 跟踪运行和步骤的开始、完成与错误 |
| AgentCatalog、AgentDiscovery、AgentConversation、IAgentHost | AgentChatView、AgentCapabilityPicker | 按来源选择 Skill、MCP 工具 / 资源 / 提示模板或 A2A 技能，使用 AG-UI 文本流进行多轮对话。连接、授权和执行由宿主提供 |
| AgentDraft、ToolReview、SharedStateSnapshot | AgentComposer、SpatialPrompts、ThoughtChain、ToolApprovalCard、ParamDiff、SharedStateView | 引用实体、呈现宿主公开进度、比较快照和单次审批 |
| A2UiSurface、ReviewNode | A2UiView、MetricDiffCard、ParameterPatchCard、CitationCard、EntityActionCard | 在受控目录中渲染指标、修订、证据与实体卡，动作交给宿主 |

Core 不依赖 Avalonia。宿主负责传输、持久化、状态来源和操作授权。单独使用 Core 时，可在没有窗口系统的环境中测试事件、步骤及投影逻辑。

## 引入项目

以下示例假设应用项目目录与 `AxisKit.Avalonia` 仓库目录同级，应用目标框架为 `net8.0` 或 `net10.0`。选择一种方式引入即可。

**直接引用源码**　将以下内容加入应用的 `.csproj`。只用无头模型时，将引用改为 `../AxisKit.Avalonia/src/AxisKit.Core/AxisKit.Core.csproj`。

```xml
<ItemGroup>
  <ProjectReference Include="../AxisKit.Avalonia/src/AxisKit.Avalonia/AxisKit.Avalonia.csproj" />
</ItemGroup>
```

**使用本地 NuGet 包**　在仓库根目录打包。三个库会一起输出到 `artifacts`，示例和测试项目不参与打包。

```sh
dotnet pack AxisKit.sln -c Release -o artifacts
```

将以下配置加入应用的 `.csproj`，在应用目录运行 `dotnet restore`。示例读取本地构建的包，版本与 [Directory.Build.props](Directory.Build.props) 保持一致。请保留现有的 Avalonia 依赖源。

```xml
<PropertyGroup>
  <RestoreAdditionalProjectSources>$(RestoreAdditionalProjectSources);$(MSBuildProjectDirectory)/../AxisKit.Avalonia/artifacts</RestoreAdditionalProjectSources>
</PropertyGroup>
<ItemGroup>
  <PackageReference Include="AxisKit.Avalonia" Version="0.4.0" />
</ItemGroup>
```

需要宿主适配器时再添加同版本的 `AxisKit.Hosting` 包。它和 UI 包分别依赖 Core，可以独立引入。

### 加载主题

桌面应用需自行引用 `Avalonia.Desktop` 与 `Avalonia.Themes.Fluent`。在 `App.axaml` 的现有主题后加载样式。若已添加 `FluentTheme`，保留一份即可。

```xml
<Application.Styles>
  <FluentTheme />
  <StyleInclude Source="avares://AxisKit.Avalonia/Themes/AxisTheme.axaml" />
</Application.Styles>
```

在窗口上设置 `Classes="axis"` 应用画布和文字样式。用 `axis-panel`、`axis-heading`、`axis-muted`、`axis-primary` 组合面板、标题、次要说明和主操作。明暗主题由宿主的 `RequestedThemeVariant` 控制。间距、圆角和状态色见 [AxisTheme.axaml](src/AxisKit.Avalonia/Themes/AxisTheme.axaml)。

### 组合一个运行面板

将以下片段放入窗口。控件使用显式命名空间，便于按需取用。

```xml
<Grid xmlns:c="using:AxisKit.Avalonia.Controls"
      xmlns:s="using:AxisKit.Avalonia.Scene"
      RowDefinitions="Auto,*,220" RowSpacing="12" Margin="16">
  <c:StatusBadge Tone="Info" Content="运行中" />
  <Grid Grid.Row="1" ColumnDefinitions="*,260" ColumnSpacing="12">
    <s:SceneViewport x:Name="Viewport" AutomationProperties.Name="示例场景，方向键旋转，Home 复位" />
    <StackPanel Grid.Column="1" Spacing="12">
      <c:FlowTimeline x:Name="Timeline" />
      <c:TrendPlot x:Name="Latency" Height="130" Unit="ms" />
    </StackPanel>
  </Grid>
  <c:TraceViewer Grid.Row="2" x:Name="Viewer" />
</Grid>
```

在窗口代码中引入 `AxisKit.Core` 和 `AxisKit.Core.Scene`，在 `InitializeComponent()` 之后设置初始数据。

```csharp
Viewport.Scene = SceneSamples.Workshop(0.47);
Timeline.ItemsSource = new[]
{
    new FlowStep("读取输入", "已完成", Tone.Success),
    new FlowStep("核对结果", "进行中", Tone.Info)
};
Latency.Values = [12, 19, 15, 22, 14, 11];

var journal = new TraceJournal(capacity: 500);
Viewer.Journal = journal;
journal.Add(new TraceEntry(DateTimeOffset.Now, "Demo", "开始核对",
    "已读取 6 个样本。", Tone.Info, "run-01"));
Viewer.Refresh();
```

多条日志可批量写入，再在 UI 线程调用一次 `Refresh()`。替换 `Scene` 和 `Values` 快照即可更新画面。已发布的集合应保持稳定。使用 MVVM 时，可以把相同属性绑定到视图模型。完整交互见 [Workspace.axaml](samples/Gallery/Workspace.axaml) 和 [工作台代码](samples/Gallery/Workspace.axaml.cs)。

## 适用范围

- **场景**使用 CPU 正交投影和按深度排序的立体几何，适合小型交互示意图。相交物体没有逐像素深度测试。趋势图按样本索引等距绘制，长序列建议先聚合。
- **协议**覆盖 AG-UI 运行、步骤、工具调用和单个工具中断，以及 A2UI 1.0 Basic Catalog 的受限子集。四种复合卡只在显式启用的本地目录中可用。宿主需拆分传输帧、隔离运行、验证动作和处理重连。接入前请核对[消息类型、白名单及容量限制](docs/agents.md)。
- **日志**默认在内存保留最近 500 条记录，可调整容量。调用方负责脱敏和长期留存。自绘场景和图表应配有文字摘要，方便使用键盘和辅助技术的读者获取关键状态。

## 构建与验证

```sh
dotnet build AxisKit.sln -c Release
dotnet test AxisKit.sln -c Release --no-build
# 在桌面图形会话中生成整页截图和浅深色对照索引
dotnet run --project samples/Gallery -c Release --no-build -- --review "$PWD/artifacts/review"
```

[测试项目](tests/AxisKit.Tests) 包含无头模型测试和 Avalonia Headless 控件测试。修改交互或主题后，建议同时运行展厅，检查明暗模式、焦点顺序、窗口缩放及空数据状态。

## 设计参考与许可

工作区、表单和列表沿用现有管理前端的操作顺序，页签、主题与表格交互参考 [SoybeanAdmin 的 Naive UI 版本](https://naive.soybeanjs.cn/home)。深色灰阶与反色主操作参考 [ShadUI](https://github.com/accntech/shad-ui)。控件使用 [Avalonia](https://github.com/AvaloniaUI/Avalonia)，相机交互参考 [Three.js OrbitControls](https://threejs.org/docs/#examples/en/controls/OrbitControls)。消息模型参考 [AG-UI 事件](https://docs.ag-ui.com/concepts/events) 与 [A2UI 1.0 规范](https://a2ui.org/specification/v1.0-a2ui/)。

代码采用 [MIT 许可证](LICENSE)。网页展厅内嵌的 Axis Gallery Sans 是 [Noto Sans SC](https://github.com/google/fonts/tree/main/ofl/notosanssc) 的重命名字形子集，遵循 [SIL OFL 1.1](samples/Gallery.Browser/wwwroot/OFL.txt)。
