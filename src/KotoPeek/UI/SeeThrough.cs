using SkiaSharp;

namespace KotoPeek.UI;

/// <summary>Lets a little of the game be seen through the windows.</summary>
internal static class SeeThrough
{
    private const byte Opacity = 242;

    /// <summary>Everything drawn until the canvas is restored is see-through as a whole, if it should be.</summary>
    public static void StartLayer(SKCanvas canvas, bool isOn)
    {
        using var paint = new SKPaint { Color = SKColors.White.WithAlpha(isOn ? Opacity : byte.MaxValue) };
        canvas.SaveLayer(paint);
    }
}
