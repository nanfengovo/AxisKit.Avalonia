using Avalonia;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media.Imaging;
using Avalonia.Styling;
using Avalonia.Threading;

namespace Gallery;

public sealed partial class App
{
    [STAThread]
    public static int Main(string[] args) =>
        AppBuilder.Configure<App>().UsePlatformDetect().StartWithClassicDesktopLifetime(args);

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is IClassicDesktopStyleApplicationLifetime desktop)
        {
            var window = new CatalogWindow();
            desktop.MainWindow = window;
            if (desktop.Args is ["--review", var directory])
            {
                window.Opened += async (_, _) => await ReviewCapture.Run(window, directory);
            }
            else if (desktop.Args is ["--capture", var file, var variant, ..])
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
