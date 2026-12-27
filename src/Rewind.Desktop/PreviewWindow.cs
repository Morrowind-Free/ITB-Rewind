using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Media.Imaging;

namespace Rewind.Desktop;

/// <summary>The small picture shown next to a row that was kept with one.</summary>
public sealed class PreviewWindow : Window
{
    readonly Image picture;

    public PreviewWindow()
    {
        SystemDecorations = SystemDecorations.None;
        CanResize = false;
        ShowInTaskbar = false;
        ShowActivated = false;
        Topmost = true;
        Background = Brushes.Transparent;
        TransparencyLevelHint = new[] { WindowTransparencyLevel.Transparent };
        Width = 368;
        Height = 232;

        picture = new Image
        {
            Stretch = Stretch.Uniform,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Center,
            VerticalAlignment = Avalonia.Layout.VerticalAlignment.Center,
        };

        Closed += (_, _) => (picture.Source as Bitmap)?.Dispose();
        Content = new Border
        {
            Background = Skin.Brush(Skin.Alpha(Skin.Panel, 245)),
            BorderBrush = Skin.Brush(Skin.Line),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(5),
            Child = picture,
        };
    }

    public void SetImage(Bitmap bitmap)
    {
        if (picture.Source is Bitmap old && !ReferenceEquals(old, bitmap)) old.Dispose();
        picture.Source = bitmap;

        var width = 360.0;
        var height = Math.Clamp(width * bitmap.PixelSize.Height / Math.Max(1.0, bitmap.PixelSize.Width), 90, 300);
        Width = width + 12;
        Height = height + 12;
    }
}
