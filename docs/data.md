# 表格、分页、日志和统计值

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

### 本地数据的状态和交互

| 操作 | 结果 |
| --- | --- |
| 在搜索框输入或设置 `Search` | 搜索所有可检索列的显示文本，忽略大小写和查询两端空白，回到第 1 页。为列设置 `Searchable: false` 可排除此列 |
| 点击列头，或聚焦后按空格 | 升序、降序、原序循环。使用 `ToggleSort(列下标)` 可触发相同操作。重复值保持输入顺序 |
| 自定义 `Compare` | 使用 `Comparison<T>` 比较两行。适合自定义顺序或混合值类型。缺省时同类型且实现 IComparable 的非字符串值使用原生比较，其余按本地化文字比较 |
| 选择一行，或聚焦列表后用方向键移动 | `SelectedItem` 返回原始数据，`SelectedIndex` 是当前页从 0 开始的下标。显式设为 -1 可清除选择。值类型可用 `HasSelection` 判断有无选中 |
| 翻页或排序 | 保留选择。选中行不在本页时 `SelectedIndex` 为 -1。若被搜索条件排除，则清除选择 |
| 调用 `Replace(items)` | 替换数据并保留搜索、排序及仍有效的页码。提供唯一且非空的 `rowKey` 时按键保留选择，否则清除。重复键会被拒绝 |
| 将 `ShowSearch` 或 `ShowPagination` 设为 false | 仅隐藏内置界面，状态仍可由外部控件驱动 |

每列的 `Width` 以 DIP 为单位，0 表示平分剩余空间。每个弹性列为横向滚动保留至少 96 DIP。表格复制输入集合与列定义，行对象本身仍由宿主管理。建议使用不可变的行对象。若更改行属性，请调用 `Replace` 更新本地数据。模型事件在调用线程同步发出，关联界面后请在 UI 线程修改模型。

### 行虚拟化

表体使用 Avalonia `ListBox` 默认的 `VirtualizingStackPanel`。给表格设置 `Height` 或放入高度受限的 Grid 星号行。若父级在垂直方向按无限高度测量，例如未限制高度的 `StackPanel`，虚拟化无法得到有效视口。隐藏分页器只会隐藏页码，页大小仍由 `Pages.PageSize` 决定。

`Rows` 提供可按索引读取的只读快照。首次读取某一行时才执行该行的列格式化函数，后续读取复用该行。翻页、替换数据或重新排序会产生新快照。`CellFactory` 仅在呈现行时运行，滚动后可能再次为同一行创建控件。请让格式化函数和工厂保持无副作用。

[十万行 Headless 测试](../tests/AxisKit.Tests/Data/DataTableVirtualizationTests.cs) 将 100,000 行放在**同一页**，在 520 × 360 的窗口内检查真实行容器、模板创建次数和格式化次数。Avalonia 11.3.23、.NET 10 的一次测量如下，具体行数会随字体和布局变化。

| 位置 | 当前已生成的行容器 | 累计创建模板 | 累计格式化行 |
| --- | ---: | ---: | ---: |
| 首屏 | 6 | 6 | 6 |
| 跳到第 100,000 行 | 6 | 12 | 12 |
| 返回首行 | 6 | 18 | 12 |

虚拟化减少了视口之外的控件创建与预先格式化。`TableState<T>` 仍会保存完整输入和索引。本地搜索需要遍历可搜索列的显示文本，排序作用于全部匹配行，枚举整个 `Rows` 也会格式化完整页面。数据量大、检索开销高或仅能按页读取时，请使用下面的宿主查询接口。

## RemoteTableState

[远程表格状态](../src/AxisKit.Core/Data/RemoteTableState.cs) 与本地状态共用 `ITableState`，可直接赋给 `DataTable.Source`。宿主订阅 `QueryRequested` 后调用 `Refresh()` 启动首个查询。组件不打开网络连接，也不要求特定后端。下面用合成数据模拟按页读取。需要为不同列映射排序字段和添加刷新按钮时，可查看[展厅示例](../samples/Gallery/Catalog.Remote.cs)。

```csharp
using AxisKit.Avalonia.Data;
using AxisKit.Core.Data;

var names = Enumerable.Range(1, 47).Select(i => $"资源 {i:00}").ToArray();
var state = new RemoteTableState<string>([new("名称", name => name)], pageSize: 4);
var table = new DataTable { Source = state, Height = 306 };

state.QueryRequested += async (_, q) =>
{
    await Task.Delay(q.Version % 2 == 0 ? 380 : 100);
    var matches = names.Where(name => name.Contains(q.Search, StringComparison.OrdinalIgnoreCase)).ToArray();
    var ordered = q.Direction switch
    {
        SortDirection.Ascending => matches.Order(),
        SortDirection.Descending => matches.OrderDescending(),
        _ => matches.AsEnumerable()
    };
    state.TryApply(q, ordered.Skip(q.Offset).Take(q.PageSize), matches.Length);
};
state.Refresh();
```

快速连续输入两个关键词时，后发的查询可能先完成。保留每个事件传入的 `TableQuery` 对象，在对应异步操作结束时原样传给 `TryApply` 或 `TryFail`。不要用届时的 `PendingQuery` 替换原请求，这会把旧数据关联到新请求。

| 请求字段 | 约定 |
| --- | --- |
| `Version` | 在同一状态对象内递增，便于记录请求次序。响应按原请求对象匹配，跨表同版本也会失效 |
| `Page`、`PageSize`、`Offset` | 页码从 1 开始，偏移从 0 开始。先筛选、排序，再按偏移取一页 |
| `Search` | 去除两端空白的搜索词。可搜索字段、大小写规则和匹配方式由宿主决定 |
| `SortColumn`、`Direction` | 列下标从 0 开始。无排序时为 -1 和 `None`。宿主将列下标映射到允许排序的字段，并为同值行提供稳定的次级排序键 |

- 修改页码、页大小、搜索词或排序都会发起查询。搜索和排序回到第 1 页。设置 `Sortable: false` 禁止列头排序。宿主负责实际搜索与排序，组件按收到的顺序展示当前页。
- 发起请求会清空当前行、选择与旧错误，`IsLoading` 变为 true。分页器保留最近一次成功的总数。`TryApply(q, items, totalCount)` 接收**当前页**和**筛选后的总条数**。总数必须非负，返回行不能为 null，数量不可超过请求页大小或剩余总条数。
- 当数据删除导致原页越界，返回空页和新总数。组件将页码收回到新的末页并自动请求一次。总数为 0 时直接显示空态。
- 失败时调用 `TryFail(q, "读取失败，请重试")` 提供可展示的错误，调用 `Refresh()` 重试。过期、重复或来自另一张表的回填返回 false，保留当前页面和加载状态。
- 所有状态变化均同步通知。接入 Avalonia 后，在 UI 线程回填。宿主可自行防抖或取消耗时请求。即使底层服务无法取消，过期结果仍会被拒绝。离开页面时由宿主管理订阅和未完成的任务。

## ProTable

`ProTable` 复用 `DataTable` 的表体、排序和虚拟化，为需要批量处理的数据增加独立复选列、可折叠筛选、固定操作列、列设置弹层和每页条数。完整的[资源列表示例](../samples/Gallery/Catalog.Enterprise.cs)使用 36 条合成记录，在内存中演示新建、编辑、详情和批量发布。

```csharp
using Avalonia.Controls;
using AxisKit.Avalonia.Data;
using AxisKit.Core.Data;

var data = new TableState<string>(["Alpha", "Bravo", "Charlie"],
    [new("名称", name => name)]);
var table = new ProTable
{
    Height = 460,
    Source = data,
    RowKey = row => row.Item,
    RowActions = row => new TextBlock { Text = $"查看 {row.Cells[0]}" }
};
table.CreateRequested += (_, _) => Console.WriteLine("新建");
table.BatchRequested += (_, _) => Console.WriteLine(string.Join(", ", table.Selection.Snapshot()));
table.RefreshRequested += (_, _) => data.Replace(["Alpha", "Bravo", "Charlie"]);
```

| 使用场景 | 行为与宿主职责 |
| --- | --- |
| 组合筛选 | `Toolbar` 显示在搜索框右侧。给 `Filters` 提供一个控件后出现筛选按钮。收起面板保留当前条件。条件变化时由宿主更新本地集合或触发远程查询 |
| 批量勾选 | `RowKey` 默认使用原始行对象，建议用全局唯一且稳定的 ID。`Selection` 独立于表格的焦点行。点击半选表头选中当前整页，再点击仅取消本页。翻页、筛选和排序保留其他页的选择。更换 `Source` 自动清空 |
| 批量操作 | 在 `BatchRequested` 中读取 `Selection.Snapshot()`，对话框中说明将影响其他页面的选择。数据删除后由宿主移除失效键。成功后调用 `Selection.Clear()` |
| 列与行 | `CellFactory` 按原列下标创建徽章等内容。`SetColumnVisible(index, false)` 隐藏列，至少保留一列。隐藏不会改变排序和搜索范围。`RowActions` 每次生成独立控件，右侧操作区宽 128 DIP，横向滚动时保持位置。`Compact` 切换行间距 |
| 分页与刷新 | 页大小可选 10、20、50，非标准的当前页大小也会显示。刷新优先通知 `RefreshRequested`，没有订阅时自动重查远程源，或重新呈现本地快照 |

`AxisKit.Core.Data.TableSelection` 可以脱离界面使用。`SetPage` 一次批量更新只通知一次，`PageState` 返回 true、false 或表示部分选择的 null。内置本地和远程页通过 `TableSelection.PageKeys` 按索引读取原始数据。默认键直接使用原始项。自定义 `RowKey` 请优先读取 `row.Item` 中的稳定 ID，显式访问 `row.Cells[i]` 时才会触发该行的格式化。第三方数据源未提供内置页快照时按其 `Rows` 枚举。

[ProTable 大表测试](../tests/AxisKit.Tests/Data/ProTableTests.cs) 在 620 × 480 的 Headless 窗口将 100,000 条数据放到同一页。使用默认键和自定义 ID 键时，滚动到末行累计格式化 12 行，勾选末行后仍为 12 行。翻到下一页再返回并全选本页，累计为 19 行。实际行数随布局变化。判断表头状态最坏仍需扫描整页键，全选还会保存所有勾选键，大规模批量操作建议限制页大小。

## Pagination

```csharp
var pages = new PageState(totalCount: 120, pageSize: 10);
var pager = new Pagination { Model = pages };
pages.Changed += (_, _) => Console.WriteLine($"跳过 {pages.Offset} 条，读取 {pages.PageSize} 条");
pages.Current = 3;
```

页码从 1 开始，空集合保留一个空页。修改 `PageSize` 会保留原页面的首条数据在新页中。独立分页器由宿主设置 `TotalCount`。绑定 `table.Source.Pages` 时总数由表格管理。聚焦分页按钮后可用左右键翻页，用 Home 或 End 到达首页或末页。窄容器自动切换到紧凑页码。

## TraceJournal 与 TraceViewer

`TraceJournal` 默认保留最近 500 条，容量可在构造时指定。`Add` 允许并发写入，按写入顺序将新记录放在最前面，超过容量时淘汰最早一条。批量写入后在 UI 线程调用 `TraceViewer.Refresh()`。开启「跟随最新」会选中首条，手动选择较早的行会暂停跟随。选中的记录被筛选排除或淘汰后，视图回到首条匹配记录。

- **读取与写入。** 日志采用不可变列表，新增和淘汰各需 O(log n) 的时间和树节点分配。无筛选的 `Snapshot()` 在短锁内读取当前列表引用，成本为 O(1)。连续读取复用同一快照。旧快照的内容不会因后续写入改变，长期保留它会延长已淘汰记录的生命周期。
- **搜索。** 级别和关键词筛选在锁外遍历快照，先检查级别，再按忽略大小写的子串匹配摘要、详情、来源、关联标识、级别或 `HH:mm:ss.fff`。时间匹配使用栈上缓冲。筛选会扫描记录及相关文本，并为 k 条结果保留 O(k) 个引用。视图更换快照后恢复旧选择最坏需扫描整份结果。
- **实测范围。** [日志测试](../tests/AxisKit.Tests/TraceJournalTests.cs) 在 .NET 10 的 960 × 340 Headless 窗口加载 100,000 条记录，首屏和末屏各有 9 个行容器。测试还验证了跨快照选择、淘汰和恢复跟随。另一项测试在预热后测量 3,000 次 `Matches`，当前线程分配为 0 字节。该数值只覆盖单条匹配，不包含构建筛选结果、写入或界面渲染。

## Statistic

```xml
<d:Statistic xmlns:d="using:AxisKit.Avalonia.Data"
             Title="响应时间" Value="16.2" Suffix="ms"
             Description="最近 5 分钟 · P95" Tone="Success" />
```

`Value` 使用宿主格式化的字符串，缺省显示横线。单位和描述可以省略。状态含义请写进标题或描述中，确保用户无需区分颜色也能理解结果。

## TrendPlot

`TrendPlot` 按输入顺序均匀排列样本，`Unit` 指定单位。默认开启 `Smooth`，使用单调三次插值和渐变面积，在极值附近收平斜率，避免制造额外峰值。设为 false 可显示折线。NaN 和无穷值表示断点，孤立样本单独标记。更新时请替换 `Values` 快照。

悬停可显示十字线、序号和值。聚焦后左右方向键跳过空值，Home 和 End 定位首尾有效样本，Esc 清除提示。只读 `HoveredIndex` 使用从 0 开始的下标，未定位时为 -1。示例见[状态与指标](../samples/Gallery/Catalog.Enterprise.cs)。

## 边界与验证

基础表格支持单列排序和单选。ProTable 通过独立的复选列提供跨页勾选和固定操作列。当前未提供单元格内编辑、任意列冻结或树状展开。可运行[查询契约及交互测试](../tests/AxisKit.Tests/Data/RemoteTableTests.cs)和虚拟化测试。详细输出会列出各视口的实际计数。

```sh
dotnet test tests/AxisKit.Tests --filter "FullyQualifiedName~Tests.Data|FullyQualifiedName~TraceJournalTests|FullyQualifiedName~TrendPlotTests" --logger "console;verbosity=detailed"
```
