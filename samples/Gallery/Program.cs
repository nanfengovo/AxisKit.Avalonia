using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Markup.Xaml.Styling;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Themes.Fluent;
using Avalonia.Threading;

namespace Gallery;

public sealed class App : Application
{
    [STAThread]
    public static int Main(string[] args) =>
        AppBuilder.Configure<App>().UsePlatformDetect().StartWithClassicDesktopLifetime(args);

    public override void Initialize()
    {
        Styles.Add(new FluentTheme
        {
            Palettes =
            {
                [ThemeVariant.Light] = new ColorPaletteResources { Accent = Avalonia.Media.Color.Parse("#202020") },
                [ThemeVariant.Dark] = new ColorPaletteResources { Accent = Avalonia.Media.Color.Parse("#E5E5E5") }
            }
        });
        var theme = new Uri("avares://AxisKit.Avalonia/Themes/AxisTheme.axaml");
        Styles.Add(new StyleInclude(theme) { Source = theme });
        RequestedThemeVariant = ThemeVariant.Dark;
    }

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new CatalogWindow();
            desktop.MainWindow = window;
            if (desktop.Args is ["--capture", var file, var variant, ..])
            {
                RequestedThemeVariant = variant == "dark" ? ThemeVariant.Dark : ThemeVariant.Light;
                window.Opened += (_, _) => DispatcherTimer.RunOnce(() =>
                {
                    if (desktop.Args.Length > 3) window.Navigate(desktop.Args[3]);
                    if (desktop.Args.Length > 4 && desktop.Args[4] == "compact")
                    {
                        window.Width = window.MinWidth;
                        window.Height = window.MinHeight;
                    }
                    window.UpdateLayout();
                    var size = PixelSize.FromSize(window.Bounds.Size, 1);
                    using var bitmap = new RenderTargetBitmap(size);
                    bitmap.Render(window);
                    bitmap.Save(file);
                    window.Close();
                }, TimeSpan.FromMilliseconds(800));
            }
        }
        base.OnFrameworkInitializationCompleted();
    }
}
