using Avalonia;
using Avalonia.Browser;
using Avalonia.Controls.ApplicationLifetimes;
using Avalonia.Media;

namespace Gallery;

public sealed partial class App
{
    private const string Family = "avares://Gallery.Browser/Fonts#Axis Gallery Sans";

    public static Task Main(string[] args) => AppBuilder.Configure<App>()
        .With(new FontManagerOptions
        {
            DefaultFamilyName = Family,
            FontFallbacks = [new FontFallback { FontFamily = new FontFamily(Family) }]
        })
        .StartBrowserAppAsync("out");

    public override void OnFrameworkInitializationCompleted()
    {
        if (ApplicationLifetime is ISingleViewApplicationLifetime single)
            single.MainView = new CatalogView { Classes = { "axis" } };
        base.OnFrameworkInitializationCompleted();
    }
}
