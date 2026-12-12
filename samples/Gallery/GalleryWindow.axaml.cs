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

public sealed class CatalogWindow : Window
{
    public CatalogView Catalog { get; } = new();

    public CatalogWindow()
    {
        Title = "AxisKit · Avalonia 组件库";
        Width = 1260;
        Height = 884;
        MinWidth = 950;
        MinHeight = 640;
        Classes.Add("axis");
        Catalog.PreviewRequested += (_, _) => new GalleryWindow().Show(this);
        Content = Catalog;
    }

    public void Navigate(string page) => Catalog.Navigate(page);
}
