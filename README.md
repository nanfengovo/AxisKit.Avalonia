# AxisKit.Avalonia

**面向桌面应用的通用 Avalonia UI 组件库。** 通过无头状态模型、可替换模板和明暗主题构建表单、导航、表格与反馈交互。可选的三维视口、事件追踪、AG-UI 与 A2UI 组件用于组合更复杂的工作台。

A native Avalonia component library with a headless .NET core, themeable primitives, forms, navigation, data tables and feedback. Optional controls add 3D views, traces and a focused subset of AG-UI and A2UI.

[设计规范与参考源](docs/design.md) · [表单](docs/forms.md) · [数据展示](docs/data.md) · [反馈](docs/feedback.md) · [3D 与趋势图](docs/scene.md) · [AG-UI 与 A2UI](docs/agents.md) · [展厅源码](samples/Gallery) · [MIT](LICENSE)

![可交互的组件总览](docs/overview.png)

<details>
<summary>深色表格与组合示例</summary>

![深色表格](docs/table.png)

![组合示例](docs/gallery.png)

![深色主题](docs/dark.png)

</details>

## 运行展厅

需要 **.NET 10 SDK** 和桌面图形环境。示例使用 **Avalonia 11.3.23**。在仓库根目录运行以下命令。

```sh
dotnet run --project samples/Gallery
```

在左侧搜索中英文组件名，选择示例可切换代码或复制片段。右上角切换主题。打开「组合示例」后拖动场景旋转视角，滚轮缩放，移动滑块观察路径进度。视口获得焦点后，可用方向键旋转、T 俯视、Home 复位。点击「确认并完成」触发一次本地操作，观察步骤变化，再选中日志行查看原始事件。示例使用合成数据，无需密钥或外部服务。

## 分层与控件

| 无头层 [AxisKit.Core](src/AxisKit.Core) | 展示层 [AxisKit.Avalonia](src/AxisKit.Avalonia) | 用途 |
| --- | --- | --- |
| NavigationState | NavMenu、Breadcrumb | 导航、分组与中英文搜索 |
| 原生操作与布局 | ActionButton、LineIcon、SurfaceCard、Avatar | 按钮尺寸、语义、忙碌状态，图标与内容容器 |
| FieldRules、OptionSearch | FormField、Input、NumberInput、SearchSelect、Segmented | 校验、过滤和键盘交互 |
| TableState、PageState | DataTable、Pagination、Statistic | 本地排序、搜索、分页、选择与统计 |
| Prompt、MessageQueue | FeedbackHost、Alert、Empty、Loading | 对话框、抽屉、短提示和页面反馈 |
| `Tone`、`FlowStep` | `StatusBadge`、`FlowTimeline` | 用文字和颜色标记状态，按宿主给定的顺序展示步骤 |
| `TraceJournal`、`TraceEntry` | `TraceViewer` | 限量存储，按关键字和级别过滤，查看可复制的详情 |
| `SceneFrame`、`SceneCamera` | `SceneViewport` | 将世界坐标投影到屏幕，叠加路径、标记和立体对象 |
| 等间隔数值序列 | `TrendPlot` | 纵轴带单位，缺失值处断开，紧凑布局隐藏刻度 |
| `AgUiRun` | 映射到 `FlowTimeline` | 跟踪运行和步骤的开始、完成与错误 |
| `A2UiSurface` | `A2UiView` | 将白名单组件树渲染为原生控件，向宿主请求动作 |

Core 不依赖 Avalonia。宿主负责传输、持久化、状态来源和操作授权。单独使用 Core 时，可在没有窗口系统的环境中测试事件、步骤及投影逻辑。

## 引入项目

以下示例假设应用项目目录与 `AxisKit.Avalonia` 仓库目录同级，应用目标框架为 `net10.0`。选择一种方式引入即可。

**直接引用源码**　将以下内容加入应用的 `.csproj`。只用无头模型时，将引用改为 `../AxisKit.Avalonia/src/AxisKit.Core/AxisKit.Core.csproj`。

```xml
<ItemGroup>
  <ProjectReference Include="../AxisKit.Avalonia/src/AxisKit.Avalonia/AxisKit.Avalonia.csproj" />
</ItemGroup>
```

**使用本地 NuGet 包**　在仓库根目录打包。两个库会一起输出到 `artifacts`，示例和测试项目不参与打包。

```sh
dotnet pack AxisKit.sln -c Release -o artifacts
```

将以下配置加入应用的 `.csproj`，在应用目录运行 `dotnet restore`。示例读取本地构建的包，版本与 [Directory.Build.props](Directory.Build.props) 保持一致。请保留现有的 Avalonia 依赖源。

```xml
<PropertyGroup>
  <RestoreAdditionalProjectSources>$(RestoreAdditionalProjectSources);$(MSBuildProjectDirectory)/../AxisKit.Avalonia/artifacts</RestoreAdditionalProjectSources>
</PropertyGroup>
<ItemGroup>
  <PackageReference Include="AxisKit.Avalonia" Version="0.1.0" />
</ItemGroup>
```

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

多条日志可批量写入，再在 UI 线程调用一次 `Refresh()`。替换 `Scene` 和 `Values` 快照即可更新画面。已发布的集合应保持稳定。使用 MVVM 时，可以把相同属性绑定到视图模型。完整交互见 [GalleryWindow.axaml](samples/Gallery/GalleryWindow.axaml) 和 [窗口代码](samples/Gallery/GalleryWindow.axaml.cs)。

## 适用范围

- **场景**使用 CPU 正交投影和按深度排序的立体几何，适合小型交互示意图。相交物体没有逐像素深度测试。趋势图按样本索引等距绘制，长序列建议先聚合。
- **协议**覆盖 AG-UI 运行与步骤生命周期，以及 A2UI 1.0 Basic Catalog 的受限子集。宿主需拆分传输帧、隔离运行、验证动作和处理重连。接入前请核对[消息类型、白名单及容量限制](docs/agents.md)。
- **日志**默认在内存保留最近 500 条记录，可调整容量。调用方负责脱敏和长期留存。自绘场景和图表应配有文字摘要，方便使用键盘和辅助技术的读者获取关键状态。

## 构建与验证

```sh
dotnet build AxisKit.sln -c Release
dotnet test AxisKit.sln -c Release --no-build
```

[测试项目](tests/AxisKit.Tests) 包含无头模型测试和 Avalonia Headless 控件测试。修改交互或主题后，建议同时运行展厅，检查明暗模式、焦点顺序、窗口缩放及空数据状态。

## 设计参考与许可

主题与工作台信息层级参考 [SoybeanAdmin](https://github.com/soybeanjs/soybean-admin) 和 [Naive UI](https://www.naiveui.com/)。控件使用 [Avalonia](https://github.com/AvaloniaUI/Avalonia)，相机交互参考 [Three.js OrbitControls](https://threejs.org/docs/#examples/en/controls/OrbitControls)。消息模型参考 [AG-UI 事件](https://docs.ag-ui.com/concepts/events) 与 [A2UI 1.0 规范](https://a2ui.org/specification/v1.0-a2ui/)。

本项目采用 [MIT 许可证](LICENSE)。
