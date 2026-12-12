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
    Paths: [new([a, b], true)],
    Boxes: [new(new(0, 2), 3, 1, 1.6, IsRack: true)],
    Vehicles: [new("V-01", new(-2, 0), Loaded: true)]);
viewport.Scene = scene;
viewport.Scene = scene with { Vehicles = [new("V-01", new(1, 0), Loaded: true)] };
```

- 用鼠标左键拖动或方向键旋转。滚轮和加减键缩放到适配比例的 0.45–5 倍。T 切换到俯视，Home 恢复默认相机。
- 相机按场景包围盒适配。提供完整路径和固定地标可避免移动过程中构图变化。地面上叠加路径，随后按距观察者的深度绘制立体对象，最后绘制标签。标签优先保留车辆和高亮点，遇到冲突换边或隐藏，最多同时显示 64 个。
- 适合小型示意场景。渲染器在 CPU 上投影立方体、裁掉背面并按面着色。相交物体没有逐像素深度测试，路径不做遮挡计算。需要海量实例、真实光照或网格模型时，可保留同一份无头数据，接入独立渲染器。
- 宿主应为视口提供 `AutomationProperties.Name` 和可读的文字信息，例如当前位置、目标和运行状态。按实际采样率更新场景，渲染器不推算移动速度，也不会自行启动计时器。

## TrendPlot

```csharp
var plot = new AxisKit.Avalonia.Controls.TrendPlot
{
    Values = new double[] { 9, 12, 8, double.NaN, 11, 16, 10 },
    Unit = "ms"
};
```

按序列索引等距绘制，横轴从 #1 起。纵轴覆盖零值，首个刻度带单位。空序列显示横线，非有限值断开折线，紧凑布局自动隐藏刻度。极值、均值和分位数由宿主计算。请替换整组 `Values` 刷新，避免将时间间隔不等的原始事件直接当等间距指标。长时间序列建议先按固定时段聚合。颜色读取 AxisInfo、AxisMuted、AxisStroke 主题资源，缺省时使用内置明暗配色。
