# 表格、分页和统计值

`AxisKit.Core.Data` 管理筛选、排序、分页和单选。它不引用 UI 类型，可以在单元测试或命令行程序中单独使用。`AxisKit.Avalonia.Data` 将快照呈现为可键盘操作的原生控件。加载 [AxisTheme](../src/AxisKit.Avalonia/Themes/AxisTheme.axaml) 后即可使用。

## DataTable

可选的 `Toolbar` 槽位放置筛选、复制等宿主操作，随表格一起显示。展厅示例使用 `Segmented` 过滤状态，然后调用 `Replace` 并回到第一页。搜索词和排序继续生效。设置稳定的 `rowKey` 可在替换数据时找回仍存在的选中行。极窄容器请将较长的操作区放到表格外。

下例中的耗时按原始数字排序，搜索使用格式化后的文本。固定宽度用于短值，名称列占据剩余空间。给表格分配有明确高度的布局区域，例如 Grid 的星号行。

```csharp
using AxisKit.Avalonia.Controls;
using AxisKit.Avalonia.Data;
using AxisKit.Core;
using AxisKit.Core.Data;

var rows = new[]
{
    new Sample(1, "Alpha", 12, true),
    new Sample(2, "Bravo", 2, false),
    new Sample(3, "Charlie", 24, true)
};
var state = new TableState<Sample>(rows,
[
    new("名称", x => x.Name),
    new("响应耗时", x => x.Duration, Width: 124, Format: x => $"{x.Duration} ms"),
    new("状态", x => x.Ready, Width: 112, Sortable: false,
        Format: x => x.Ready ? "就绪" : "等待")
], pageSize: 2, rowKey: x => x.Id);

var table = new DataTable
{
    Height = 240,
    CellFactory = (row, index) => index == 2 && row.Item is Sample sample
        ? new StatusBadge { Content = row.Cells[index], Tone = sample.Ready ? Tone.Success : Tone.Warning }
        : null,
    Source = state
};
state.SelectionChanged += (_, _) => Console.WriteLine(state.SelectedItem?.Name);

public sealed record Sample(int Id, string Name, int Duration, bool Ready);
```

也可在 XAML 中使用 `xmlns:d="using:AxisKit.Avalonia.Data"`，再设置 `<d:DataTable Source="{Binding Table}" />`，其中 Table 为视图模型上的 `TableState<Sample>` 属性。自定义单元格时，先设置 `CellFactory` 再提供 `Source`。工厂每次返回新的控件，返回 null 时展示默认纯文本。

### 状态和交互

| 操作 | 结果 |
| --- | --- |
| 在搜索框输入或设置 `Search` | 搜索所有可检索列的显示文本，忽略大小写和查询两端空白，回到第 1 页。为列设置 `Searchable: false` 可排除此列 |
| 点击列头，或聚焦后按空格 | 升序、降序、原序循环。使用 `ToggleSort(列下标)` 可触发相同操作。重复值保持输入顺序 |
| 自定义 `Compare` | 使用 `Comparison<T>` 比较两行。适合自定义顺序或混合值类型。缺省时同类型且实现 IComparable 的非字符串值使用原生比较，其余按本地化文字比较 |
| 选择一行，或聚焦列表后用方向键移动 | `SelectedItem` 返回原始数据，`SelectedIndex` 是当前页从 0 开始的下标。显式设为 -1 可清除选择。值类型可用 `HasSelection` 判断有无选中 |
| 翻页或排序 | 保留选择。选中行不在本页时 `SelectedIndex` 为 -1。若被搜索条件排除，则清除选择 |
| 调用 `Replace(items)` | 替换数据并保留搜索、排序及仍有效的页码。提供唯一且非空的 `rowKey` 时按键保留选择，否则清除。重复键会被拒绝 |
| 将 `ShowSearch` 或 `ShowPagination` 设为 false | 仅隐藏内置界面，状态仍可由外部控件驱动 |

每列的 `Width` 以 DIP 为单位，0 表示平分剩余空间。每个弹性列为横向滚动保留至少 96 DIP。数据和列定义在传入时复制为快照。重新读取可变行对象时应调用 `Replace`。模型事件在调用线程同步发出，关联界面后请在 UI 线程修改模型。

## Pagination

```csharp
var pages = new PageState(totalCount: 120, pageSize: 10);
var pager = new Pagination { Model = pages };
pages.Changed += (_, _) => Console.WriteLine($"跳过 {pages.Offset} 条，读取 {pages.PageSize} 条");
pages.Current = 3;
```

页码从 1 开始，空集合保留一个空页。修改 `PageSize` 会保留原页面的首条数据在新页中。独立分页器由宿主设置 `TotalCount`。绑定 `table.Source.Pages` 时总数由表格管理。聚焦分页按钮后可用左右键翻页，用 Home 或 End 到达首页或末页。窄容器自动切换到紧凑页码。

## Statistic

```xml
<d:Statistic xmlns:d="using:AxisKit.Avalonia.Data"
             Title="响应时间" Value="16.2" Suffix="ms"
             Description="最近 5 分钟 · P95" Tone="Success" />
```

`Value` 使用宿主格式化的字符串，缺省显示横线。单位和描述可以省略。状态含义请写进标题或描述中，确保用户无需区分颜色也能理解结果。

## 边界与验证

内置表格针对本地集合，支持单列排序、关键词搜索和单选。搜索遍历内存中的数据，排序针对完整匹配集。远程大数据建议单独使用 `PageState`，由宿主实现请求、取消和过期响应处理。当前实现没有可编辑单元格、冻结列、树状展开或多选功能。

```sh
dotnet test tests/AxisKit.Tests --filter FullyQualifiedName~Tests.Data
```
