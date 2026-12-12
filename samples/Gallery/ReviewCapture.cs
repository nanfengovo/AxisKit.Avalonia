using Avalonia;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.VisualTree;
using AxisKit.Avalonia.Controls;
using AxisKit.Avalonia.Feedback;

namespace Gallery;

public partial class CatalogView
{
    internal void ResetReview()
    {
        Navigate("home");
        _pagesByTab.Clear();
        _tabs.Clear();
        _tabs.Add("home");
        UpdateTabs();
        SetAppearance(0, false);
    }
}

// Repeatable captures of the actual controls, using only the gallery's synthetic sessions.
internal static class ReviewCapture
{
    public static async Task Run(CatalogWindow window, string root)
    {
        var view = window.Catalog;
        // Scale the full document inside a real window. Virtualizing panels receive the full
        // effective viewport, even on displays shorter than the example being captured.
        var original = view.Bounds.Size;
        if (original.Width < 1 || original.Height < 1) original = window.ClientSize;
        view.Width = original.Width;
        view.Height = original.Height;
        window.Content = null;
        window.Content = new Viewbox { Child = view };
        window.UpdateLayout();
        var scroll = view.FindControl<ScrollViewer>("Scroll")!;
        var feedback = view.FindControl<FeedbackHost>("Feedback")!;
        var states = new (string Route, string State)[]
        {
            ("home", ""), ("all", ""), ("agent", ""), ("agent", "stream"), ("agent", "review"), ("chat", ""),
            ("messages", ""), ("tools", ""), ("team", ""), ("spatial", ""), ("diagnostics", ""), ("prompts", ""),
            ("scene", ""), ("scene", "top"), ("table", ""), ("table", "filter"),
            ("button", ""), ("button", "busy"), ("button", "code"), ("icon", ""), ("design", ""),
            ("layout", ""), ("nav", ""), ("input", ""), ("select", ""), ("form", ""), ("form", "error"),
            ("status", ""), ("flow", ""), ("message", ""), ("message", "toast"), ("overlay", ""),
            ("overlay", "modal"), ("overlay", "drawer"), ("form", "selection"), ("home", "rail"), ("home", "palette"), ("home", "preferences"), ("home", "accent")
        };
        void Click(string? content = null, string? name = null)
        {
            var button = view.GetVisualDescendants().OfType<Button>().First(b =>
                b.IsEffectivelyVisible && (name != null ? b.Name == name : Equals(b.Content, content)));
            button.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
        }
        foreach (var theme in new[] { "light", "dark" })
        {
            var directory = Path.Combine(root, theme);
            Directory.CreateDirectory(directory);
            Application.Current!.RequestedThemeVariant = theme == "dark" ? ThemeVariant.Dark : ThemeVariant.Light;
            view.ResetReview();
            foreach (var (route, state) in states)
            {
                feedback.ClearMessages();
                window.Navigate(route);
                window.UpdateLayout();
                await Task.Delay(120);
                switch (state)
                {
                    case "top": Click(name: "AxisZ"); break;
                    case "filter":
                        Click("筛选");
                        var filters = view.GetVisualDescendants().OfType<RevealPanel>().Single(p => p.Name == "FilterReveal");
                        // An occluded window may get fewer frames than the transition duration suggests.
                        for (var attempt = 0; ; attempt++)
                        {
                            window.UpdateLayout();
                            if (filters.Child is { } child && child.DesiredSize.Height > 0 &&
                                filters.Bounds.Height >= child.DesiredSize.Height - 1) break;
                            if (attempt == 100) throw new TimeoutException("Table filters did not finish expanding.");
                            await Task.Delay(50);
                        }
                        break;
                    case "stream":
                        var composer = view.GetVisualDescendants().OfType<AxisKit.Avalonia.Agents.AgentComposer>().Single();
                        composer.Text = "/调整采样 22";
                        Click(name: "Submit");
                        break;
                    case "review":
                        await Task.Delay(1650);
                        break;
                    case "busy": Click("提交"); break;
                    case "code": Click("代码"); break;
                    case "error": Click("创建项目"); break;
                    case "toast":
                        feedback.ShowMessage("已保存主题设置", AxisKit.Core.Tone.Success);
                        feedback.ShowMessage("导出任务正在排队");
                        break;
                    case "modal": Click("打开对话框"); break;
                    case "drawer": Click("编辑属性"); break;
                    case "selection":
                        var team = view.GetVisualDescendants().OfType<AxisKit.Avalonia.Forms.SearchSelect>().First();
                        team.SelectedItem = "研发";
                        var input = team.GetVisualDescendants().OfType<TextBox>().First();
                        input.Focus();
                        input.SelectAll();
                        break;
                    case "rail": Click(name: "Collapse"); break;
                    case "palette": view.OpenCommands(); break;
                    case "preferences": Click(name: "Preferences"); break;
                    case "accent":
                        Click(name: "Preferences");
                        window.UpdateLayout();
                        var choice = view.GetVisualDescendants().OfType<TextBlock>().First(t => t.Text == "翡翠")
                            .GetVisualAncestors().OfType<Button>().First();
                        choice.RaiseEvent(new RoutedEventArgs(Button.ClickEvent));
                        view.GetVisualDescendants().OfType<AxisKit.Avalonia.Forms.Segmented>().Single().SelectedIndex = 1;
                        Click("应用");
                        break;
                }
                await Task.Delay(state is "error" or "code" || route == "home" ? 810 : 305);
                window.UpdateLayout();
                var size = state is "" or "code" or "review" or "stream" or "filter"
                    ? new Size(original.Width, Math.Ceiling(original.Height + Math.Max(0, scroll.Extent.Height - scroll.Viewport.Height)))
                    : original;
                scroll.Offset = default;
                view.Height = size.Height;
                window.UpdateLayout();
                scroll.Offset = default;
                window.UpdateLayout();
                var file = Path.Combine(directory, route + (state == "" ? "" : "-" + state) + ".png");
                using var bitmap = new RenderTargetBitmap(PixelSize.FromSize(size, 1));
                bitmap.Render(view);
                bitmap.Save(file);
                Console.WriteLine(file);
                view.Height = original.Height;
                window.UpdateLayout();
                if (state == "palette") view.FindControl<CommandPalette>("Palette")!.Close();
                if (state == "top") Click(name: "Reset");
                if (state == "filter") Click("收起");
                if (state == "rail") Click(name: "Collapse");
                if (state == "code") Click("收起");
                if (state == "error") Click("重置");
                feedback.CancelPrompt();
                if (state == "busy") await Task.Delay(1220);
            }
        }
        using var template = typeof(ReviewCapture).Assembly.GetManifestResourceStream("Gallery.ReviewIndex.html")!;
        using var reader = new StreamReader(template);
        File.WriteAllText(Path.Combine(root, "index.html"), reader.ReadToEnd());
        window.Close();
    }
}
