# 表单与选择

表单按人实际输入的顺序排列，标签放在编辑器上方。提示说明格式，错误说明可采取的修正。沿用 [SoybeanAdmin](https://github.com/soybeanjs/soybean-admin) 的紧凑间距和 [Naive UI](https://www.naiveui.com/) 的字段组合方式，控件使用 Avalonia 的原生焦点、文本编辑和选择行为。

## 从一个表单开始

在应用加载 FluentTheme 和 AxisTheme。AXAML 页面引入 `xmlns:f="using:AxisKit.Avalonia.Forms"`。示例的视图模型公开 `Name`、`Group`、`Groups`、`Percent`、`Views`、`ViewIndex`，其中 Groups 和 Views 可用字符串数组。开启编译绑定时，页面的 x:DataType 应指向该视图模型。

```xml
<StackPanel Spacing="16" MaxWidth="400">
  <f:FormField x:Name="NameField" Label="项目名称" IsRequired="True"
               RequiredMessage="请输入项目名称" Help="最多 40 个字符">
    <f:Input Text="{Binding Name}" MaxLength="40" AllowClear="True" Placeholder="项目名称"/>
  </f:FormField>
  <f:FormField x:Name="GroupField" Label="所属分组" IsRequired="True">
    <f:SearchSelect ItemsSource="{Binding Groups}" SelectedItem="{Binding Group}"
                    Placeholder="搜索分组" EmptyText="没有匹配的分组"/>
  </f:FormField>
  <f:FormField Label="进度">
    <f:NumberInput Value="{Binding Percent}" Minimum="0" Maximum="100" Increment="5" Unit="%"/>
  </f:FormField>
  <f:FormField Label="显示方式">
    <f:Segmented ItemsSource="{Binding Views}" SelectedIndex="{Binding ViewIndex}"/>
  </f:FormField>
</StackPanel>
```

提交时调用每个字段的 `Validate()`，避免遇到首个错误后跳过其余字段。重置时修改绑定数据，再调用 `ResetValidation()`。

```csharp
bool nameValid = NameField.Validate();
bool groupValid = GroupField.Validate();
if (!nameValid || !groupValid)
    return;
```

## 交互约定

| 组件 | 组合与行为 |
| --- | --- |
| FormField | 可包装 TextBox、Input、SearchSelect、NumericUpDown、NumberInput、单选列表或切换控件。自定义编辑器可用 Validate(value) 传入值。默认失焦校验，ValidateOnLostFocus 可关闭。已校验字段在编辑时重新校验。Error 优先于本地校验，其次显示 Help。必填校验只判断 null 或纯空白文本，要求确认勾选时请加 Validator。 |
| Input | 原生 TextBox，Prefix 和 Suffix 接受文本或图标。AllowClear 默认为 true。只读状态隐藏清空。IsPassword 启用掩码，AllowReveal 默认为 false，开启后可显隐，焦点离开控件会重新遮盖。业务层负责敏感值的存储策略。 |
| NumberInput | 基于 NumericUpDown，保留键盘步进、格式化和区域设置。默认 ClipValueToMinMax 为 true。Unit 只参与显示。 |
| SearchSelect | 本地字符串单选。支持替换 ItemsSource 或使用 ObservableCollection。点击展开，上下键切换高亮，Enter 或点击提交，Escape 恢复原值，清空按钮取消选择。筛选本身不会提交自由文本。 |
| Segmented | 基于 ListBox 的等宽选项组，可替换 ItemTemplate，沿用 SelectedIndex、SelectedItem 与 SelectionChanged。左右键循环，Home、End 跳转首尾。窄区域或长列表建议用 SearchSelect。 |

## 无头逻辑与扩展

```csharp
using AxisKit.Core.Forms;

var check = FieldRules.Combine<string?>(
    FieldRules.Required("名称不能为空"),
    FieldRules.MaxLength(40, "名称不能超过 40 个字符"));
NameField.Validator = value => check(value as string);

var search = new OptionSearch();
search.SetOptions(["Amber", "Azure", "Silver"]);
search.Filter("a");
search.Move(1);
// search.Highlighted 为 Azure
```

`FieldRules.Combine` 返回首个错误，`Range` 与 `MaxLength` 允许空值，按需要组合 Required。OptionSearch 过滤空白选项，按原顺序去重，使用不区分大小写的子串匹配。SearchSelect 聚焦本地选项，远端分页和授权交给宿主。

在 [Forms.axaml](../src/AxisKit.Avalonia/Forms/Forms.axaml) 调整外观。颜色取自 AxisPanel、AxisText、AxisStroke、AxisMuted、AxisInfo、AxisError 等动态资源。若覆盖 SearchSelect 模板，应保留 PART_Input、PART_Toggle、PART_Popup、PART_List 与 PART_Empty。输入框和数值框继承原生主题，可分别使用 `TextBox.axis-input` 和 `NumericUpDown.axis-number` 选择器。

验证命令为 `dotnet test tests/AxisKit.Tests --filter FullyQualifiedName~Forms`。
