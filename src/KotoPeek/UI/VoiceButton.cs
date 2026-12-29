using KotoPeek.Settings;
using SkiaSharp;

namespace KotoPeek.UI;

/// <summary>The small button that switches between the male and the female voice.</summary>
public static class VoiceButton
{
    public const int Size = 42;

    // Pixel art of 16 x 16
    private static readonly SKPath Male = SKPath.ParseSvgPathData(
        "M9 2h5v5h-2V5h-1v1h-1v1H9V6h1V5h1V4H9zM4 6h4v1h1v1h1v4H9v1H8v1H4v-1H3v-1H2V8h1V7h1zM4 8v4h4V8z");
    private static readonly SKPath Female = SKPath.ParseSvgPathData(
        "M6 1h4v1h1v1h1v4h-1v1h-1v1H9v2h2v2H9v2H7v-2H5v-2h2V9H6V8H5V7H4V3h1V2h1zM6 3v4h4V3z");

    private static readonly SKColor Blue = SKColor.Parse("#5cb8ff");
    private static readonly SKColor Pink = SKColor.Parse("#ff7ba8");

    static VoiceButton() => Male.FillType = Female.FillType = SKPathFillType.EvenOdd;

    public static SKBitmap Render(ModSettings settings, bool isHovered, float scale)
    {
        Theme theme = Themes.Get(settings.Theme, settings.Dark);
        int pixels = (int)MathF.Ceiling(Size * scale);
        var picture = new SKBitmap(new SKImageInfo(pixels, pixels, SKColorType.Rgba8888, SKAlphaType.Premul));
        using var canvas = new SKCanvas(picture);
        canvas.Clear(SKColors.Transparent);
        canvas.Scale(scale);
        SeeThrough.StartLayer(canvas, settings.SeeThrough);
        theme.Skin.DrawBox(canvas, theme, new SKSize(Size, Size), isLight: isHovered);
        canvas.Restore();

        using var paint = new SKPaint { Color = theme.Ink(settings.VoiceIsMale ? Blue : Pink), IsAntialias = true };
        canvas.Translate(8, 8);
        canvas.Scale(26 / 16f);
        canvas.DrawPath(settings.VoiceIsMale ? Male : Female, paint);
        return picture;
    }
}
