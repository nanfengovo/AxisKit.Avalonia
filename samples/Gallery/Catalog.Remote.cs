using AxisKit.Avalonia.Controls;
using AxisKit.Avalonia.Data;
using AxisKit.Core.Data;

namespace Gallery;

public partial class CatalogView
{
    private sealed record RemoteAsset(int Id, string Name, int Size);

    private void RemoteTable()
    {
        var assets = Enumerable.Range(1, 47).Select(i =>
            new RemoteAsset(i, $"{(i % 2 == 0 ? "插图" : "图标")}资源 {i:00}", 9 + i * 17 % 240)).ToArray();
        var state = new RemoteTableState<RemoteAsset>(
        [
            new("文件名", asset => asset.Name),
            new("大小 (KB)", asset => asset.Size, 136)
        ], pageSize: 4);
        var status = Muted("");
        state.QueryRequested += async (_, query) =>
        {
            status.Text = $"本地模拟查询 #{query.Version}   ·   第 {query.Page} 页   ·   每页 {query.PageSize} 条";
            await Task.Delay(query.Version % 2 == 0 ? 380 : 100);
            var matches = assets.Where(asset => asset.Name.Contains(query.Search, StringComparison.OrdinalIgnoreCase)).ToArray();
            var ordered = (query.SortColumn, query.Direction) switch
            {
                (0, SortDirection.Ascending) => matches.OrderBy(x => x.Name),
                (0, SortDirection.Descending) => matches.OrderByDescending(x => x.Name),
                (1, SortDirection.Ascending) => matches.OrderBy(x => x.Size),
                (1, SortDirection.Descending) => matches.OrderByDescending(x => x.Size),
                _ => matches.OrderBy(x => x.Id)
            };
            state.TryApply(query, ordered.Skip(query.Offset).Take(query.PageSize), matches.Length);
        };
        var table = new DataTable
        {
            Height = 306,
            Source = state,
            Toolbar = Action("刷新", state.Refresh, icon: Glyph.Refresh)
        };
        state.Refresh();
        Example("远程分页与排序 · 本地模拟", Stack(false, status, table), """
            var names = Enumerable.Range(1, 47).Select(i => $"资源 {i:00}").ToArray();
            var state = new RemoteTableState<string>([new("名称", name => name)], pageSize: 4);
            state.QueryRequested += (_, q) =>
            {
                var matches = names.Where(name => name.Contains(q.Search)).ToArray();
                var ordered = q.Direction switch
                {
                    SortDirection.Ascending => matches.Order(),
                    SortDirection.Descending => matches.OrderDescending(),
                    _ => matches.AsEnumerable()
                };
                state.TryApply(q, ordered.Skip(q.Offset).Take(q.PageSize), matches.Length);
            };
            state.Refresh();
            var table = new DataTable { Source = state, Height = 306 };
            """);
    }
}
