# 空间协作与同步回放

在展厅打开「Agent 组件 → 空间协作」。点选对象后，输入框会增加一个可移除的引用。拖动「移动对象」检查批注跟随，添加批注后询问「核对批注」。在实体面板里跳转到关联对象，原有引用保持不变。对话使用合成场景和本地事件流。

## 连接对象

```csharp
using AxisKit.Avalonia.Agents;
using AxisKit.Core.Agents.Spatial;
using AxisKit.Core.Scene;

var frame = SceneSamples.Workshop();
var context = new SpatialContext(frame);
var vehicle = frame.Vehicles[0].Target;
context.Select(vehicle);
context.SetDetails(vehicle, [new("采样间隔", "2 秒")], [new("目标", frame.Markers[^1].Target)]);
var note = context.Annotate(vehicle, "复核当前位置");
var map = new SceneAnnotation { Context = context, MentionOnPick = true };
var details = new EntityInspector { Context = context };
var panel = new SpatialConversation { Context = context, Conversation = session };
```

`session` 由宿主提供，见[会话接入](agent-ecosystem.md)。示例布局见 [Catalog.SpatialAgents.cs](../samples/Gallery/Catalog.SpatialAgents.cs)。为地图和对话指定可用高度，窄窗口使用上下排列。

- **SceneAnnotation** 使用对象类型和 ID 追踪批注，标记跟随缩放、旋转和新快照。支持新增、编辑、完成、重开、移除及按列表定位。被遮挡或不可投影的批注仍保留在列表中。编辑已有批注按其 ID 保存。
- **EntityInspector** 显示坐标、类型、状态、宿主属性、关联对象及批注。关联跳转只改变选择，失效对象禁止跳转。
- **SpatialConversation** 使用已有的 `AgentChatView`。仅显式引用或启用了 `MentionOnPick` 的点选才将对象带入输入区。按 Enter 可引用已选对象。程序调用 `Select` 不会提交消息。上下文只传递类型化引用，宿主须在发送时核对可见性与权限，按需快照获准的属性。
- 通过 `context.Update(nextFrame)` 更新不可变快照。当前帧缺失或重名的对象会从有效选择与输入候选中移除。批注保留，恢复同一唯一标识时重新显示。不同场景或用户请更换上下文和会话，避免重用对象身份。批注为本地内存数据，持久化和多人合并由宿主负责。

## 对比时间线

```csharp
var a = new ScenarioTrack("A", TimeSpan.FromSeconds(42), t => SceneSamples.Workshop(t.TotalSeconds / 42));
var b = new ScenarioTrack("B", TimeSpan.FromSeconds(27), t => SceneSamples.Workshop(t.TotalSeconds / 27));
var model = new ScenarioComparison(a, b);
var compare = new ScenarioCompare { Model = model, Height = 376 };
model.Seek(TimeSpan.FromSeconds(19));
model.SetSpeed(2);
model.Play();
```

两侧使用同一个绝对时间。第 30 秒时 B 停在终点，A 继续移动。任一侧旋转、改变视角或缩放会同步另一侧的相机参数，场景包围盒仍各自适配。按同一类型和 ID 联动选择，缺少对应对象时清空另一侧选择。复位将时间移到起点并停止播放。

`ScenarioCompare` 挂载期间使用本地时钟推进模型，视图离开可视树时停止定时器。同一模型只配一个驱动时钟。在无头测试中单独调用 `Advance` 即可模拟时间。采样器须为同步且确定性的函数，重放前应先在宿主完成数据读取。两侧快照均得到后才更新显示。
