using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using AxisKit.Avalonia.Controls;
using AxisKit.Avalonia.Data;
using AxisKit.Avalonia.Forms;
using AxisKit.Core;
using AxisKit.Core.Data;

namespace Gallery;

public partial class CatalogView
{
    private sealed record Asset(int Id, string Name, string Type, int Size, string Owner, string Status);

    private static Grid Pair(Control first, Control second)
    {
        var grid = new Grid { ColumnDefinitions = new ColumnDefinitions("*,*"), ColumnSpacing = 18 };
        Grid.SetColumn(second, 1);
        grid.Children.Add(first);
        grid.Children.Add(second);
        return grid;
    }

    private void EnterpriseTable()
    {
        string[] names = ["图标资源", "交互原型", "布局规范", "设计源文件", "组件清单", "变更说明"];
        string[] types = ["SVG", "HTML", "PDF", "FIG", "JSON", "MD"];
        string[] authors = ["林晓", "叶青", "顾辰", "简宁"];
        string[] states = ["全部", "已发布", "审核中", "草稿"];
        var assets = Enumerable.Range(0, 36).Select(i => new Asset(i + 1, $"{names[i % 6]} {i / 6 + 1:00}",
            types[i % 6], 15 + i * 37 % 430, authors[i % 4], i < 3 ? states[1] : states[2 + i % 2])).ToList();
        var source = new TableState<Asset>(assets,
        [
            new("文件名", x => x.Name), new("类型", x => x.Type, 84),
            new("大小", x => x.Size, 110, Format: x => $"{x.Size} KB"),
            new("负责人", x => x.Owner, 96), new("状态", x => x.Status, 108)
        ], rowKey: x => x.Id);
        var category = new Segmented { ItemsSource = states, SelectedIndex = 0, Width = 268 };
        var kind = new SearchSelect { ItemsSource = types, Placeholder = "全部类型" };
        var owner = new SearchSelect { ItemsSource = authors, Placeholder = "全部人员" };
        var filters = Pair(new FormField { Label = "文件类型", LabelPlacement = FormLabelPlacement.Left, Content = kind },
            new FormField { Label = "负责人", LabelPlacement = FormLabelPlacement.Left, Content = owner });
        var table = new ProTable
        {
            Height = 678, Toolbar = category, Filters = filters,
            RowKey = row => ((Asset)row.Item).Id,
            RowActions = row => Operations((Asset)row.Item),
            CellFactory = (row, col) => col == 4 && row.Item is Asset asset
                ? Badge(asset.Status, asset.Status == states[1] ? Tone.Success : asset.Status == states[2] ? Tone.Warning : Tone.Neutral)
                : null,
            Source = source
        };

        void Apply(bool firstPage = true)
        {
            source.Replace(assets.Where(a =>
                (category.SelectedIndex <= 0 || a.Status == states[category.SelectedIndex]) &&
                (kind.SelectedItem == null || a.Type == kind.SelectedItem) &&
                (owner.SelectedItem == null || a.Owner == owner.SelectedItem)));
            if (firstPage) source.Pages.Current = 1;
        }

        async Task EditAsset(Asset? asset)
        {
            var title = new Input { Text = asset?.Name, Placeholder = "输入文件名", MaxLength = 48 };
            var type = new SearchSelect { ItemsSource = types, SelectedItem = asset?.Type ?? types[0] };
            var person = new SearchSelect { ItemsSource = authors, SelectedItem = asset?.Owner ?? authors[0] };
            var body = Stack(false,
                new FormField { Label = "文件名", IsRequired = true, Content = title },
                new FormField { Label = "文件类型", Content = type },
                new FormField { Label = "负责人", Content = person });
            if (!await Feedback.ShowDrawerAsync(asset == null ? "新建资源" : "编辑资源", body, "保存", "取消")) return;
            if (string.IsNullOrWhiteSpace(title.Text) || type.SelectedItem == null || person.SelectedItem == null)
            {
                Feedback.ShowMessage("请填写完整的资源信息", Tone.Warning);
                return;
            }
            var updated = new Asset(asset?.Id ?? assets.Count + 1, title.Text.Trim(), type.SelectedItem,
                asset?.Size ?? 0, person.SelectedItem, asset?.Status ?? states[3]);
            if (asset == null)
            {
                assets.Insert(0, updated);
                category.SelectedIndex = 0;
                owner.ClearSelection();
                kind.ClearSelection();
                source.Search = "";
            }
            else assets[assets.IndexOf(asset)] = updated;
            Apply(asset == null);
            Feedback.ShowMessage("已更新本地示例", Tone.Success);
        }

        Control Operations(Asset item)
        {
            var edit = Action("编辑", () => _ = EditAsset(item), ButtonKind.Text);
            var preview = Action("详情", () => _ = Feedback.ShowDialogAsync(item.Name,
                $"{item.Type}   ·   {item.Size} KB\n{item.Owner}   ·   {item.Status}", "知道了", "关闭"), ButtonKind.Text);
            edit.Size = preview.Size = ControlSize.Small;
            var actions = Stack(true, edit, preview);
            actions.Spacing = 0;
            actions.HorizontalAlignment = HorizontalAlignment.Center;
            return actions;
        }

        category.SelectionChanged += (_, _) => Apply();
        kind.SelectionChanged += (_, _) => Apply();
        owner.SelectionChanged += (_, _) => Apply();
        table.CreateRequested += async (_, _) => await EditAsset(null);
        table.RefreshRequested += (_, _) =>
        {
            Apply(false);
            Feedback.ShowMessage("已刷新当前页", Tone.Success);
        };
        table.BatchRequested += async (_, _) =>
        {
            var keys = table.Selection.Snapshot().Cast<int>().ToHashSet();
            if (!await Feedback.ShowDialogAsync("批量发布", $"将选中的 {keys.Count} 份资源标记为已发布？包括其他页面的选择。", "发布", "取消")) return;
            for (var i = 0; i < assets.Count; ++i)
                if (keys.Contains(assets[i].Id)) assets[i] = assets[i] with { Status = states[1] };
            table.Selection.Clear();
            Apply(false);
            Feedback.ShowMessage($"已发布 {keys.Count} 份示例资源", Tone.Success);
        };
        Example("资源列表", table, """
            var source = new TableState<string>(["图标", "插图"], [new("名称", name => name)]);
            var table = new ProTable { Height = 360, Source = source };
            table.BatchRequested += (_, _) => Console.WriteLine(table.Selection.Count);
            """);
        RemoteTable();
    }

    private void EnterpriseInputs()
    {
        Example("文本与前后缀", Pair(
            new FormField { Label = "搜索", Content = new Input { Prefix = new LineIcon { NameKey = Glyph.Search, Width = 16, Height = 16 }, Placeholder = "搜索文件或成员" } },
            new FormField { Label = "访问地址", Content = new Input { Text = "studio", Prefix = "https://", Suffix = ".example" } }),
            """<f:Input Text="studio" Prefix="https://" Suffix=".example" AllowClear="True"/>""");
        Example("密码与数值", Pair(
            new FormField { Label = "访问口令", Content = new Input { Text = "demo-only", AllowClear = false, IsPassword = true, AllowReveal = true } },
            new FormField { Label = "容量上限", Content = new NumberInput { Value = 250, Minimum = 5, Maximum = 2000, Increment = 5, Unit = "MB" } }),
            """
            <f:Input IsPassword="True" AllowReveal="True" AllowClear="False"/>
            <f:NumberInput Value="250" Minimum="5" Maximum="2000" Increment="5" Unit="MB"/>
            """);
        Example("只读与禁用", Pair(new Input { Text = "只读内容，可以复制", IsReadOnly = true },
            new Input { Text = "当前不可用", IsEnabled = false }), """<f:Input Text="只读内容" IsReadOnly="True"/>""");
    }

    private void EnterpriseForm()
    {
        var name = new Input { Placeholder = "输入项目名称", MaxLength = 40 };
        var code = new Input { Text = "axis", Prefix = "@", MaxLength = 24 };
        var group = new SearchSelect { AllowClear = false, ItemsSource = ["设计", "研发", "产品"], Placeholder = "选择所属团队" };
        var owner = new SearchSelect { AllowClear = false, ItemsSource = ["林晓", "顾辰", "叶青"], Placeholder = "选择负责人" };
        var quota = new NumberInput { Minimum = 1, Maximum = 1_000, Value = 50, Unit = "GB" };
        var visible = new Segmented { ItemsSource = new[] { "私有", "团队", "公开" }, SelectedIndex = 1 };
        var note = new TextBox { Watermark = "说明项目用途，便于协作成员了解背景", AcceptsReturn = true, Height = 80, MaxLength = 200 };
        var title = new FormField { Label = "项目名称", Content = name, IsRequired = true, Help = "最多 40 个字符" };
        var handle = new FormField
        {
            Label = "项目标识", Content = code, IsRequired = true, Help = "试用 axis 或 studio 检查重名",
            Validator = value => value is string s && s.All(c => char.IsAsciiLetterOrDigit(c) || c == '-')
                ? null : "只允许英文字母、数字和短横线",
            AsyncValidator = async (value, token) =>
            {
                await Task.Delay(420, token);
                return string.Equals(value as string, "axis", StringComparison.OrdinalIgnoreCase) ? "该标识已被使用，试试 studio" : null;
            }
        };
        var team = new FormField { Label = "所属团队", Content = group, IsRequired = true };
        var lead = new FormField { Label = "负责人", Content = owner, IsRequired = true };
        var submit = Action("创建项目", null, ButtonKind.Primary, Glyph.Check);
        var reset = Action("重置", () =>
        {
            name.Text = code.Text = note.Text = null;
            group.ClearSelection();
            owner.ClearSelection();
            quota.Value = 50;
            visible.SelectedIndex = 1;
            foreach (var field in new[] { title, handle, team, lead }) field.ResetValidation();
        });
        submit.Click += async (_, _) =>
        {
            submit.IsBusy = true;
            try
            {
                var valid = title.Validate() & team.Validate() & lead.Validate();
                if (await handle.ValidateAsync() && valid && title.Validate() && team.Validate() && lead.Validate())
                    Feedback.ShowMessage("校验通过，示例数据仅保留在当前页面", Tone.Success);
            }
            finally { submit.IsBusy = false; }
        };
        var storage = new FormField { Label = "存储容量", Content = quota };
        var access = new FormField { Label = "可见范围", Content = visible };
        var description = new FormField { Label = "项目说明", Content = note };
        var actions = Stack(true, reset, submit);
        actions.HorizontalAlignment = HorizontalAlignment.Right;
        actions.Spacing = 8;
        var form = Stack(false, Pair(title, handle), Pair(team, lead), Pair(storage, access), description, actions);
        FormField[] fields = [title, handle, team, lead, storage, access, description];
        form.SizeChanged += (_, e) =>
        {
            var wide = e.NewSize.Width >= 750;
            foreach (var field in fields)
                field.LabelPlacement = wide ? FormLabelPlacement.Left : FormLabelPlacement.Top;
            form.Spacing = wide ? 12 : 16;
        };
        Example("新建项目", form, """
            var field = new FormField { Label = "项目标识", LabelPlacement = FormLabelPlacement.Left,
                LabelWidth = 84, IsRequired = true, Content = new Input() };
            field.AsyncValidator = async (value, token) =>
            {
                await Task.Delay(420, token);
                return value as string == "axis" ? "该标识已被使用" : null;
            };
            var valid = await field.ValidateAsync();
            """);
    }

    private void EnterpriseDisplay()
    {
        var chart = new TrendPlot { Values = Curve, Unit = "ms", Height = 210 };
        var mode = new Segmented { ItemsSource = new[] { "平滑", "折线" }, Width = 158, SelectedIndex = 0 };
        mode.SelectionChanged += (_, _) => chart.Smooth = mode.SelectedIndex == 0;
        var metrics = Pair(Pair(new Statistic { Title = "请求数", Value = "1,248" },
                new Statistic { Title = "成功率", Value = "99.8", Suffix = "%", Tone = Tone.Success }),
            Pair(new Statistic { Title = "平均响应", Value = Curve.Average().ToString("F1"), Suffix = "ms" }, mode));
        Example("响应耗时", Stack(false, metrics, chart, Muted("悬停查看采样值，聚焦后可用方向键逐点浏览。")),
            """<c:TrendPlot Values="{Binding Samples}" Unit="ms" Smooth="True" Height="210" />""");
        Example("状态标签", Stack(true, Badge("等待", Tone.Neutral), Badge("同步中", Tone.Info), Badge("成功", Tone.Success),
            Badge("警告", Tone.Warning), Badge("失败", Tone.Error)), """<c:StatusBadge Tone="Success" Content="成功"/>""");
    }
}
