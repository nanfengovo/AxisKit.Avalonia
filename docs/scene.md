# 正交场景与趋势图

## 3D 视口

`AxisKit.Core.Scene` 包含几何快照和可独立测试的 `SceneCamera`。使用右手坐标，XY 表示地面，Z 表示向上高度。车辆航向用弧度，零朝 +X，正方向转向 +Y。建议坐标单位为米，车辆长约 1.5 个世界单位。盒体的位置取底面中心，宽、深、高依次沿 X、Y、Z 延伸。

```csharp
using AxisKit.Core.Scene;
using AxisKit.Avalonia.Scene;

var viewport = new SceneViewport { Scene = SceneSamples.Workshop(0.35) };
viewport.TopView();
viewport.ZoomBy(1.2);
viewport.ResetView();
```

使用已有数据时，在 UI 线程替换整个快照。未变化的集合可以复用，显示期间请勿修改其内容。

```csharp
var a = new ScenePoint(-4, 0);
var b = new ScenePoint(4, 0);
var scene = new SceneFrame(
    Markers: [new("A", a), new("B", b, true)],
    Paths: [new([a, b], true) { Id = "route" }],
    Boxes: [new(new(0, 2), 3, 1, 1.6, IsRack: true) { Id = "rack-01" }],
    Vehicles: [new("V-01", new(-2, 0), Loaded: true)]);
viewport.Scene = scene;
viewport.Scene = scene with { Vehicles = [new("V-01", new(1, 0), Loaded: true)] };
```

- 用鼠标左键拖动或方向键旋转。滚轮和加减键缩放到适配比例的 0.45–5 倍。T 切换到俯视，Home 恢复默认相机。
- 相机按场景包围盒适配。提供完整路径和固定地标可避免移动过程中构图变化。地面上叠加路径，随后按距观察者的深度绘制立体对象，最后绘制标签。单帧最多显示 64 个文字标签。
- 适合小型示意场景。渲染器在 CPU 上投影立方体、裁掉背面并按面着色。相交物体没有逐像素深度测试，路径不做遮挡计算。需要海量实例、真实光照或网格模型时，可保留同一份无头数据，接入独立渲染器。
- 宿主应为视口提供 `AutomationProperties.Name` 和可读的文字信息，例如当前位置、目标和运行状态。按实际采样率更新场景，渲染器不推算移动速度，也不会自行启动计时器。

## 车辆与地标标签

- 车辆使用深色底和细引线，优先放在车顶上方。空载为白点，`Loaded = true` 时为琥珀点并显示实体载荷。提供无障碍说明时，应在视口旁以文字同步当前载荷状态。
- 站点和其他地标使用小字号文字，只有字形周围加对比描边。选中、推荐和高亮的地标加粗，不加整块背景。车辆停在地标上时，文字会尝试移到车身投影外侧。
- 先放车辆，再放地标。各组内优先放置选中、推荐对象。每个 14 DIP 网格只保留一个地标文字候选，候选位置避开已有标签、引线和车身。地标文字还会避开立体盒体。位置不足时隐藏部分文字，仍可使用键盘查找具有有效 ID 的对象。
- 点击可见文字与直接点击对象效果相同。立体物体的可见面优先于地面标记，标记优先于路径。同类标记或路径的点击范围交叠时，优先使用距离指针最近的对象，距离相同再按绘制顺序判断。

## SceneHud · 空间检查与对话

需要在场景中比较路线、查看对象详情或引用对象时使用 `SceneHud`。它组合了原有 `SceneViewport`、图层开关、三轴视图选择器和 `SpatialAnchorPopover`。直接使用 `SceneViewport` 的应用不会自动增加这些控件。

```csharp
using AxisKit.Avalonia.Agents;
using AxisKit.Avalonia.Scene;
using AxisKit.Core.Agents;
using AxisKit.Core.Scene;

var composer = new AgentComposer();
var hud = new SceneHud
{
    Height = 400,
    Scene = SceneSamples.Workshop(.35),
    Prediction = new GhostPathLayer(
        [new(-7, -3), new(0, -3), new(0, 3), new(7, 3)],
        TimeSpan.FromSeconds(84), TimeSpan.FromSeconds(68))
};
hud.Viewport.SelectedTarget = new(SceneObjectKind.Vehicle, "V-01");
hud.MentionRequested += (_, e) =>
    composer.Mention(new AgentEntity($"{e.Target.Kind}/{e.Target.Id}", e.Label));
hud.Scene = SceneSamples.Workshop(.52);
```

### 操作与投影

- 单击右上角的 Z、Y、X 分别切换到俯视、正视、侧视，中心按钮复位。也可调用 `TopView()`、`FrontView()`、`SideView()` 和 `ResetView()`。正视和侧视为严格的立面投影，地面路径会重叠。需要核对平面位置时使用俯视。立面模式下 `SceneCamera.Elevation(...).Unproject(...)` 无法确定唯一地面交点，会抛出 `InvalidOperationException`。
- `hud.Layers` 支持双向绑定。地标、普通路径、突出路径和预测分别对应 `SceneLayers.Markers`、`Network`、`Route`、`Prediction`。切换不会改变相机的适配范围。关闭对象所在图层会清除该选择并从键盘和鼠标拾取中排除它。无头宿主可调用 `frame.WithLayers(layers)` 获取相同的可见对象。
- `SceneFrame.Resolve(target)` 返回名称、状态、对象坐标和连接引线的空间坐标。车辆和盒体的引线从顶部引出，路线使用中间线段的中点。浮窗会随视角、缩放、窗口大小和新快照更新。锚点离开视口或空间过小时浮窗隐藏，建议给视口至少 420 × 320 DIP。自定义标注可监听 `Viewport.ViewChanged`，用 `Viewport.Project(point)` 转换到本地 DIP。
- 只有主动点击“@ 加入对话”才触发 `MentionRequested`，选择、推荐、移动和关闭浮窗均不会提交对话。宿主应在发送时核对最新场景中的对象身份和权限。可单独使用 `SpatialAnchorPopover`，为其设置 `Anchor` 并处理 `DismissRequested`。

### 预测路线

`GhostPathLayer` 接收至少两个有限坐标点和两段非负预计时长。当前路线与替代路线应有相同的起止条件。`DurationDelta` 等于替代时长减去当前时长，负值代表节约时间。暖色虚线不参与对象拾取，绘制在路网上方、立体物体下方。宿主负责提供路线与时长，组件只负责显示差异，不计算路径或执行操作。

将 `AnimatePrediction` 设为 `false` 可保留静态虚线并停止动画。关闭预测图层、清空预测数据或从视觉树移除控件时也会停止动画。给定路线应位于现有场景范围内，避免切换对比时相机跳动。

## 对象拾取与 Agent 建议

底图、物体和路线使用黑白与石墨灰。推荐对象带暖棕色虚线，已选对象带高对比实线。两种轮廓可以同时出现，用户可对照推荐与实际选择。宿主应在视口旁同时写出目标名称和理由。

| 输入 | 显示与事件 |
| --- | --- |
| 宿主设置 `SuggestedTarget` | 只标记建议，不改变选择、焦点或相机 |
| 宿主设置 `SelectedTarget` | 更新选中轮廓，不触发用户事件。该属性支持双向绑定 |
| 点击标签、立体物体、标记或路径 | 更新选择并触发 `TargetPicked`。移动达到 5 DIP 即进入旋转，不触发点击 |
| PageDown 或 PageUp | 按车辆、标记、路径、盒体的顺序循环选择，下标符合场景集合顺序 |
| 点击空白或 Esc | 清除选择，`TargetPicked` 的 Target 为 null。建议仍保留 |
| Enter | 若当前选择仍有效，触发 `TargetActivated`，可由宿主打开详情 |

```csharp
var suggested = new SceneTarget(SceneObjectKind.Vehicle, "V-01");
if (viewport.Scene?.GetTargets().Contains(suggested) == true)
    viewport.SuggestedTarget = suggested;

viewport.TargetPicked += (_, e) =>
    Console.WriteLine(e.Target is null ? "已取消选择" : $"选中 {e.Target.Kind} · {e.Target.Id}");
viewport.TargetActivated += (_, e) =>
    Console.WriteLine(e.Target == viewport.SuggestedTarget ? "打开建议对象详情" : "打开其他对象详情");
```

`SceneTarget` 由类别与区分大小写的 ID 组成。建议为每个对象设置长期稳定的 `Id`。车辆和标记缺少 ID 时使用标签。未命名的路径和盒体仅用于展示。空白 ID、同类重复 ID 和无效几何不参与选择。更新快照后，选择随同一 ID 移动，失效的选择自动清除，不产生用户事件。`PickAt(Point)` 查询最后一帧中本地 DIP 坐标对应的对象，尚未渲染时返回 null。

从 Agent 消息提取候选目标后，宿主要先核对当前会话、场景和允许的 ID。切换场景时清空过期建议，避免同名对象误关联。将用户选择与 [AG-UI 步骤及 A2UI 界面](agents.md) 关联时，保留建议来源、用户所选对象和运行标识。激活事件仅表示用户希望查看对象，后续业务操作需要宿主另行校验和确认。

## TrendPlot

```csharp
var plot = new AxisKit.Avalonia.Controls.TrendPlot
{
    Values = new double[] { 9, 12, 8, double.NaN, 11, 16, 10 },
    Unit = "ms"
};
```

按序列索引等距绘制，横轴从 #1 起。纵轴覆盖零值，首个刻度带单位。空序列显示横线，非有限值断开折线，紧凑布局自动隐藏刻度。极值、均值和分位数由宿主计算。请替换整组 `Values` 刷新，避免将时间间隔不等的原始事件直接当等间距指标。长时间序列建议先按固定时段聚合。颜色读取 AxisInfo、AxisMuted、AxisStroke 主题资源，缺省时使用内置明暗配色。

在 `SceneHud` 中，标签布局会避开图层条、坐标轴、耗时对比和跟随浮窗的实际边界。图层开关或镜头改变后会重新计算位置。浮层下方的点选不会返回被遮住的标签。空间不足时会隐藏放不下的标签，仍可用 PgUp 和 PgDn 遍历可见对象。可在展厅切到 Z 轴俯视并切换「预测」，观察左下角 A · 01 标签随耗时浮条移动。
