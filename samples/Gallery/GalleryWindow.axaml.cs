using Avalonia;
using Avalonia.Controls;
using Avalonia.Styling;

namespace Gallery;

public partial class GalleryWindow : Window
{
    public GalleryWindow()
    {
        InitializeComponent();
        ThemeButton.Click += (_, _) => Application.Current!.RequestedThemeVariant =
            ActualThemeVariant == ThemeVariant.Light ? ThemeVariant.Dark : ThemeVariant.Light;
    }
}

public partial class CatalogWindow
{
    private void Dashboard() => Examples.Children.Add(new Workspace());
}
